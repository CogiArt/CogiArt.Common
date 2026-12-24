// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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

    private static async Task ShouldRefuseEverySensitiveRouteAsync(AuthTestHost app, string cookie, string expected)
    {
        var sensitive = app.App.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<KcFreshSignInMetadata>() is not null
                || endpoint.Metadata.GetMetadata<KcRefusedAtHouseMetadata>() is not null)
            .Select(endpoint => (
                Method: endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods[0],
                Path: "/" + Regex.Replace(endpoint.RoutePattern.RawText!.TrimStart('/'), @"\{[^}]+\}", Guid.NewGuid().ToString())))
            .ToList();

        sensitive.ShouldContain(route => route.Path.EndsWith(AuthRoutes.StepUp, StringComparison.Ordinal));
        sensitive.ShouldContain(route => route.Path.EndsWith(AuthRoutes.Password, StringComparison.Ordinal));
        sensitive.ShouldContain(route => route.Path.EndsWith(expected, StringComparison.Ordinal));
        foreach (var (method, path) in sensitive)
        {
            using var response = await app.SendAsync(new HttpMethod(method), path, new { password = AuthTestHost.Password }, cookie);

            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, method + " " + path);
            response.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.NotFromHereValue], path);
        }
    }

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
