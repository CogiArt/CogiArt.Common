// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Store;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.Devices.Endpoints;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.McpClient;
using CogiArt.Common.Api.Tests.Devices;
using CogiArt.Common.Api.Tests.Testing;
using CogiArt.Common.Api.Tests.Api;
using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

[TestFixture]
[Category("Integration")]
public sealed class SignInAtHouseTests
{
    private const string SetupPath = "/api/session/setup";
    private const string LoginPath = "/api/session/login";
    private const string StatePath = "/api/session";

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Without_either_mark_the_owner_sets_up_and_signs_in_as_before()
    {
        await using var app = await StartAsync(atHouse: false);
        var cookie = await app.SetUpOwnerAsync();

        using var login = await app.PostAsync(LoginPath, new { password = AuthTestHost.Password });
        var state = await StateAsync(app, cookie);

        login.IsSuccessStatusCode.ShouldBeTrue();
        state.State.ShouldBe(SessionStates.SignedIn);
        state.SignInAtHouse.ShouldBeFalse();
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task Either_mark_alone_keeps_the_own_door_closed(bool setting, bool row)
    {
        string cookie;
        await using (var before = await StartAsync(atHouse: false))
        {
            cookie = await before.SetUpOwnerAsync();
            if (row)
            {
                await MarkRowAsync(before);
            }
        }

        await using var app = await StartAsync(setting);
        var checkedPasswords = app.Hasher.Verifications;

        using var login = await app.PostAsync(LoginPath, new { password = AuthTestHost.Password });
        var state = await StateAsync(app, cookie);

        login.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        app.Hasher.Verifications.ShouldBe(checkedPasswords);
        state.State.ShouldBe(SessionStates.SignedOut);
        state.SignInAtHouse.ShouldBeTrue();
    }

    [Test]
    public async Task Every_sensitive_action_of_a_house_session_is_refused_the_password_way_included()
    {
        string cookie;
        await using (var before = await StartAsync(atHouse: false))
        {
            cookie = await before.SetUpOwnerAsync();
            await using var scope = before.App.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<OwnProofLinkedTestDbContext>().Set<OwnerSession>()
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.AuthMethod, OwnerAuthMethod.Linked));
        }

        await using var app = await StartAsync(atHouse: true);
        await ShouldRefuseEverySensitiveRouteAsync(app, cookie, AppLinkRoutes.Source);
    }

    [Test]
    public async Task A_marked_row_alone_closes_the_areas_too_also_token_creation_without_a_fresh_sign_in()
    {
        string cookie;
        await using (var before = await AuthTestHost.StartAsync<OwnProofAreasTestDbContext>(common: Areas))
        {
            cookie = await before.SetUpOwnerAsync();
        }

        await using var app = await AuthTestHost.StartAsync<OwnProofAreasTestDbContext>(
            common: options =>
            {
                Areas(options);
                options.Auth.FreshSignInForMcpTokens = false;
            },
            map: host =>
            {
                host.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName, (_, _) => { });
                host.MapCogiArtCommonMcpClient((_, _) => { });
                host.MapCogiArtCommonDevices((_, _) => { });
            });
        await using (var scope = app.App.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<OwnProofAreasTestDbContext>();
            await context.Set<OwnerAccount>().ExecuteUpdateAsync(set => set.SetProperty(owner => owner.SignInAtHouse, true));
            await context.Set<OwnerSession>()
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.AuthMethod, OwnerAuthMethod.Linked));
        }

        await ShouldRefuseEverySensitiveRouteAsync(app, cookie, McpRoutes.Tokens);

        // Every writing route either refuses a house session or stands in this list on purpose.
        var open = new List<string>();
        foreach (var (method, path, pattern) in Routes(app, _ => true).Where(route => route.Method != HttpMethod.Get.Method)
            .OrderBy(route => route.Pattern.EndsWith(AuthRoutes.Logout, StringComparison.Ordinal)))
        {
            using var response = await app.SendAsync(new HttpMethod(method), path, new { password = AuthTestHost.Password }, cookie);
            if (!response.Headers.TryGetValues(KcFreshSignIn.HeaderName, out var values) || !values.Contains(KcFreshSignIn.NotFromHereValue))
            {
                open.Add(method + " " + pattern);
            }
        }

        open.Order(StringComparer.Ordinal).ShouldBe(OpenToAHouseSession.Order(StringComparer.Ordinal));
    }

    private static readonly string[] OpenToAHouseSession =
    [
        // Takes access away, or belongs to a device or a token of its own.
        "DELETE api/devices/pairing-code", "DELETE api/devices/self", "DELETE api/devices/{deviceId:guid}",
        "DELETE api/mcp-client/connections/{connectionId:guid}", "DELETE api/mcp/tokens/{tokenId:guid}",
        "POST api/devices/pair", "POST mcp", "POST mcp/",
        // Refuses on its own: no password, no setup and no setup code at the house.
        "POST api/session/login", "POST api/session/logout", "POST api/session/setup", "POST api/session/setup/authenticator",
        "POST api/session/setup/code",
        // Reads only: the sign-in log, sent as a write so that it can take a proof where each action has its own.
        "POST api/session/events",
        // Asks for no fresh sign-in in any app: names and checks.
        "POST api/mcp-client/connections/{connectionId:guid}/test",
        "POST api/mcp-client/connections/{connectionId:guid}/tools/refresh", "PUT api/devices/{deviceId:guid}",
        // Only partly open: refused for the bodies that loosen something, see The_partly_open_routes_refuse_what_loosens.
        "PUT api/mcp-client/connections/{connectionId:guid}", "PUT api/mcp-client/tools/{toolId:guid}/policy",
    ];

    // Areas this host does not map, so their writing routes are not listed above: LLM providers and models, the app link, the
    // sign-in right, speech and the profile.

    [Test]
    public async Task The_partly_open_routes_refuse_what_loosens()
    {
        string cookie;
        await using (var before = await AuthTestHost.StartAsync<OwnProofAreasTestDbContext>(common: Areas))
        {
            cookie = await before.SetUpOwnerAsync();
        }

        await using var app = await AuthTestHost.StartAsync<OwnProofAreasTestDbContext>(
            common: Areas, map: host => host.MapCogiArtCommonMcpClient((_, _) => { }));
        var connectionId = Guid.NewGuid();
        await using (var scope = app.App.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<OwnProofAreasTestDbContext>();
            context.Add(new McpClientConnection
            {
                Id = connectionId, Key = "other", Name = "Other", BaseUrl = "https://other.example.test/mcp/", ReachesOutside = true,
                CreatedUtc = DateTime.UtcNow,
            });
            await context.SaveChangesAsync();
            await context.Set<OwnerAccount>().ExecuteUpdateAsync(set => set.SetProperty(owner => owner.SignInAtHouse, true));
            await context.Set<OwnerSession>()
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.AuthMethod, OwnerAuthMethod.Linked));
        }

        var loosening = new (string Path, object Body)[]
        {
            ($"/api/mcp-client/connections/{connectionId}", new { name = "Other", enabled = true, reachesOutside = false }),
            ($"/api/mcp-client/tools/{Guid.NewGuid()}/policy", new { policy = "Allowed", fingerprint = "f" }),
        };
        foreach (var (path, body) in loosening)
        {
            using var response = await app.SendAsync(HttpMethod.Put, path, body, cookie);

            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            response.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.NotFromHereValue], path);
        }
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task On_a_server_no_setup_code_is_written_and_no_setup_authenticator_is_offered(bool setting, bool row)
    {
        if (row)
        {
            await using var context = new OwnProofLinkedTestDbContext(
                new DbContextOptionsBuilder<OwnProofLinkedTestDbContext>()
                    .UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);
            context.Add(new OwnerAccount
            {
                Id = SingleOwnerId.OwnerId, SignInAtHouse = true, CreatedUtc = DateTime.UtcNow, PasswordChangedUtc = DateTime.UtcNow,
            });
            await context.SaveChangesAsync();
        }

        var file = Path.Combine(Path.GetTempPath(), "kc-house-" + Guid.NewGuid().ToString("N"), "code.txt");
        var logs = new LogCapture();

        await using var app = await StartAsync(setting, serverCodeFile: file, logs: logs);
        using var enrolment = await app.PostAsync("/" + AuthRoutes.SetupAuthenticator, new { });
        using var setup = await app.PostAsync(SetupPath, new { password = AuthTestHost.Password });

        File.Exists(file).ShouldBeFalse();
        enrolment.IsSuccessStatusCode.ShouldBeFalse();
        setup.IsSuccessStatusCode.ShouldBeFalse();
        logs.Messages.Any(message => message.Contains("Auth.SignInAtHouse is not set", StringComparison.Ordinal)).ShouldBe(!setting);
    }

    [Test]
    public async Task The_mark_on_an_existing_owner_keeps_what_the_row_held()
    {
        await using var app = await StartAsync(atHouse: false);
        await app.SetUpOwnerAsync();
        await using var scope = app.App.Services.CreateAsyncScope();
        var owners = scope.ServiceProvider.GetRequiredService<IOwnerAccountRepository>();
        var before = (await owners.FindAsync(CancellationToken.None))!;

        await owners.MarkSignInAtHouseAsync(DateTime.UtcNow.AddDays(1));
        var after = (await owners.FindAsync(CancellationToken.None))!;

        after.SignInAtHouse.ShouldBeTrue();
        after.PasswordHash.ShouldBe(before.PasswordHash);
        after.CreatedUtc.ShouldBe(before.CreatedUtc);
        after.PasswordChangedUtc.ShouldBe(before.PasswordChangedUtc);
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public async Task A_reset_leaves_an_owner_of_the_house_marked_and_opens_no_setup(bool setting, bool row)
    {
        await using (var before = await StartAsync(atHouse: false))
        {
            await before.SetUpOwnerAsync();
            if (row)
            {
                await MarkRowAsync(before);
            }
        }

        await using (var resetting = await StartAsync(setting))
        {
            await using var scope = resetting.App.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IOwnerReset>().ResetAsync(DateTime.UtcNow);
        }

        var file = Path.Combine(Path.GetTempPath(), "kc-house-" + Guid.NewGuid().ToString("N"), "code.txt");
        await using var app = await StartAsync(atHouse: false, serverCodeFile: file);
        using var setup = await app.PostAsync(SetupPath, new { password = AuthTestHost.Password });
        var state = await StateAsync(app, null);

        File.Exists(file).ShouldBeFalse();
        setup.IsSuccessStatusCode.ShouldBeFalse();
        state.SignInAtHouse.ShouldBeTrue();
        await using var check = app.App.Services.CreateAsyncScope();
        var owner = await check.ServiceProvider.GetRequiredService<IOwnerAccountRepository>().FindAsync(CancellationToken.None);
        owner!.PasswordHash.ShouldBeEmpty();
    }

    [Test]
    public void The_setting_needs_the_auth_area() =>
        Should.Throw<Exception>(() => AuthTestHost.StartAsync<OwnProofLinkedTestDbContext>(
                auth =>
                {
                    auth.SignInAtHouse = true;
                    auth.Enabled = false;
                }))
            .ToString().ShouldContain(KcAuthOptions.HouseWithoutAuthMessage);

    [Test]
    public async Task With_the_setting_and_no_owner_there_is_no_setup()
    {
        await using var app = await StartAsync(atHouse: true);

        using var setup = await app.PostAsync(SetupPath, new { password = AuthTestHost.Password });
        var state = await StateAsync(app, null);

        setup.IsSuccessStatusCode.ShouldBeFalse();
        state.State.ShouldBe(SessionStates.SignedOut);
        state.SetupCodeRequired.ShouldBeFalse();
        state.SignInAtHouse.ShouldBeTrue();
        await using var scope = app.App.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<OwnProofLinkedTestDbContext>().Set<OwnerAccount>().AnyAsync()).ShouldBeFalse();
    }

    [Test]
    public void The_setting_needs_the_linked_side() =>
        Should.Throw<Exception>(() => AuthTestHost.StartAsync(auth => auth.SignInAtHouse = true))
            .ToString().ShouldContain(KcAuthOptions.HouseWithoutLinkedMessage);

    [Test]
    public void The_setting_excludes_a_proof_per_action() =>
        Should.Throw<Exception>(() => AuthTestHost.StartAsync<OwnProofLinkedTestDbContext>(
                auth => (auth.SignInAtHouse, auth.OwnProofPerAction) = (true, true),
                common: options =>
                {
                    options.Llm.Enabled = true;
                    options.Llm.SecretPurpose = "tests.llm.v1";
                    options.AppLink.LinkedEnabled = true;
                    options.AppLink.SecretPurpose = "tests.app-link.v1";
                    options.AppLink.AppName = AppLinkLinkedHost.AppName;
                }))
            .ToString().ShouldContain(KcAuthOptions.HouseWithOwnProofMessage);

    private static async Task ShouldRefuseEverySensitiveRouteAsync(AuthTestHost app, string cookie, string expected)
    {
        var sensitive = Routes(app, endpoint => endpoint.Metadata.GetMetadata<KcFreshSignInMetadata>() is not null
            || endpoint.Metadata.GetMetadata<KcRefusedAtHouseMetadata>() is not null
            || endpoint.Metadata.GetMetadata<KcProvenAtHouseMetadata>() is not null);

        sensitive.ShouldContain(route => route.Path.EndsWith(AuthRoutes.StepUp, StringComparison.Ordinal));
        sensitive.ShouldContain(route => route.Path.EndsWith(AuthRoutes.Password, StringComparison.Ordinal));
        sensitive.ShouldContain(route => route.Path.EndsWith(expected, StringComparison.Ordinal));
        foreach (var (method, path, _) in sensitive)
        {
            using var response = await app.SendAsync(new HttpMethod(method), path, new { password = AuthTestHost.Password }, cookie);

            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, method + " " + path);
            response.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.NotFromHereValue], path);
        }
    }

    private static List<(string Method, string Path, string Pattern)> Routes(AuthTestHost app, Func<RouteEndpoint, bool> wanted) =>
        app.App.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(wanted)
            .Select(endpoint => (
                Method: endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods[0] ?? HttpMethod.Post.Method,
                Path: "/" + Regex.Replace(endpoint.RoutePattern.RawText!.TrimStart('/'), @"\{[^}]+\}", Guid.NewGuid().ToString()),
                Pattern: endpoint.RoutePattern.RawText!.TrimStart('/')))
            .ToList();

    private static void Areas(CogiArtCommonOptions options)
    {
        options.Mcp.Enabled = true;
        KcMcpOptionsTests.Valid(options.Mcp);
        options.McpClient.Enabled = true;
        KcMcpClientOptionsTests.Valid(options.McpClient);
        options.Devices.Enabled = true;
        KcDevicesOptionsTests.Valid(options.Devices);
        options.Devices.Scopes = [KcDevicesOptionsTests.ValidScope];
    }

    private static Task<AuthTestHost> StartAsync(bool atHouse, string? serverCodeFile = null, LogCapture? logs = null) =>
        AuthTestHost.StartAsync<OwnProofLinkedTestDbContext>(
            auth => auth.SignInAtHouse = atHouse,
            logs: logs, serverMode: serverCodeFile is not null,
            common: options =>
            {
                if (serverCodeFile is not null)
                {
                    options.Hosting.Mode = KcHostingMode.Server;
                    options.Hosting.PublicOrigin = "https://app.example.test";
                    options.Auth.SetupCodeFile = serverCodeFile;
                }

                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = "tests.llm.v1";
                options.AppLink.LinkedEnabled = true;
                options.AppLink.SecretPurpose = "tests.app-link.v1";
                options.AppLink.AppName = AppLinkLinkedHost.AppName;
            },
            map: host => host.MapCogiArtCommonAppLinkLinked(
                KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { }));

    private static async Task MarkRowAsync(AuthTestHost app)
    {
        await using var scope = app.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OwnProofLinkedTestDbContext>().Set<OwnerAccount>()
            .ExecuteUpdateAsync(set => set.SetProperty(owner => owner.SignInAtHouse, true));
    }

    private static async Task<SessionStateSummary> StateAsync(AuthTestHost app, string? cookie)
    {
        using var response = await app.GetAsync(StatePath, cookie);
        return (await response.Content.ReadFromJsonAsync<SessionStateSummary>())!;
    }
}
