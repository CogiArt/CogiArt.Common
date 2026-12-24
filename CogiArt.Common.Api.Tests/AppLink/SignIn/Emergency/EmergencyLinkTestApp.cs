// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Devices;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn.Emergency;

/// <summary>
/// An app whose owner signs in at a house that never answers: every call to it is counted and fails. <see cref="OpenAsHouseAsync"/>
/// opens a session the way the shared sign-in does.
/// </summary>
internal sealed class EmergencyLinkTestApp : IAsyncDisposable
{
    internal const string Origin = "http://127.0.0.1:5100";
    private const string HouseSignInPath = "/test/signed-in-at-house";
    private const string Marker = SignInPages.ReturnPath + EmergencyLinkRules.Fragment;

    private readonly SwitchableSourceHandler _house;

    private EmergencyLinkTestApp(SwitchableSourceHandler house, ManualTimeProvider time, LogCapture logs)
    {
        _house = house;
        Time = time;
        Logs = logs;
    }

    internal ManualTimeProvider Time { get; }

    internal LogCapture Logs { get; }

    internal AuthTestHost Host { get; private set; } = null!;

    internal int CallsToTheHouse { get; private set; }

    internal DateTime Now => Time.GetUtcNow().UtcDateTime;

    internal static async Task<EmergencyLinkTestApp> StartAsync(
        bool atHouse = true, string? returnOrigin = Origin, string? file = null, bool serverMode = false,
        bool atHouseBySetting = false)
    {
        var house = new SwitchableSourceHandler(new HttpClientHandler());
        var app = new EmergencyLinkTestApp(house, new ManualTimeProvider(DateTimeOffset.UtcNow), new LogCapture());
        house.Instead = _ =>
        {
            app.CallsToTheHouse++;
            throw new HttpRequestException("off");
        };
        app.Host = await AuthTestHost.StartAsync<SignInLinkedTestDbContext>(
            time: app.Time, logs: app.Logs, serverMode: serverMode,
            common: options =>
            {
                options.AppLink.ReturnOrigin = serverMode ? null : returnOrigin;
                options.Auth.SignInAtHouse = atHouseBySetting;
                options.AppLink.EmergencyLinkFile = file;
                if (serverMode)
                {
                    options.Hosting.Mode = KcHostingMode.Server;
                    options.Hosting.PublicOrigin = "https://app.example.test";
                    options.Auth.SetupCodeFile = Path.Combine(Path.GetTempPath(), "kc-emergency-" + Guid.NewGuid().ToString("N"), "code.txt");
                }

                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = "tests.llm.v1";
                options.AppLink.LinkedEnabled = true;
                options.AppLink.SecretPurpose = "tests.app-link.v1";
                options.AppLink.AppName = AppLinkLinkedHost.AppName;
                options.AppLink.CheckInterval = TimeSpan.FromDays(30);
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
                options.Devices.Enabled = true;
                KcDevicesOptionsTests.Valid(options.Devices);
                options.Devices.Scopes = [KcDevicesOptionsTests.ValidScope];
            },
            services: services =>
            {
                services.PostConfigure<HttpClientFactoryOptions>(AppLinkHttpClientNames.Source, options =>
                    options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = house));
                services.AddSingleton<AppLinkNameResolver>(new FixedNameResolver());
                services.AddOptions<HttpClientFactoryOptions>(AppLinkHttpClientNames.SourceOfThisServer)
                    .PostConfigure<AppLinkThisMachineDialer>((options, dialer) =>
                    {
                        options.HandlerLifetime = Timeout.InfiniteTimeSpan;
                        options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = new ThisMachineStandIn(dialer, house));
                    });
                services.AddCogiArtCommonSignInLinked<SignInLinkedTestDbContext>();
            },
            map: web =>
            {
                web.MapCogiArtCommonSignInLinked((_, _) => { });
                web.MapCogiArtCommonLlm((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
                web.MapPost(HouseSignInPath, SignedInAtHouseAsync);
            });
        if (atHouse)
        {
            await app.WithAsync(services => services.GetRequiredService<IOwnerAccountRepository>().MarkSignInAtHouseAsync(app.Now));
        }

        return app;
    }

    /// <summary>A link to the house as pairing leaves it, for the sessions the house opens.</summary>
    internal Task ConnectAsync(AppLinkLinkState state = AppLinkLinkState.Active) => WithAsync(async services =>
    {
        var protector = services.GetRequiredService<AppLinkSecretProtector>();
        var context = services.GetRequiredService<SignInLinkedTestDbContext>();
        await context.Set<AppLinkSource>().ExecuteDeleteAsync();
        context.Add(new AppLinkSource
        {
            Id = AppLinkSource.SingleId, LinkId = Guid.NewGuid(), SourceAddress = "http://localhost/", SourceName = "House", State = state,
            ProtectedToken = protector.Protect(Encoding.UTF8.GetBytes("not-a-real-token")), ProtectedLinkKey = protector.Protect(new byte[32]),
        });
        await context.SaveChangesAsync();
    });

    /// <returns>The cookie of a session the house opened; null when it was not opened</returns>
    internal async Task<string?> OpenAsHouseAsync(bool restricted = false)
    {
        using var response = await Host.PostAsync($"{HouseSignInPath}?restricted={restricted}");
        return response.StatusCode == HttpStatusCode.OK ? AuthTestHost.SessionCookie(response) : null;
    }

    private static async Task<IResult> SignedInAtHouseAsync(
        HttpContext http, bool restricted, ISignInLinkedSessions sessions, ISignInLinkedRepository rows, SignInLinkReader links,
        TimeProvider time)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var id = Guid.NewGuid();
        var ends = now.AddDays(6);
        if (await sessions.AddAsync(http, id, ends, string.Empty, restricted) is not { } secret)
        {
            return Results.Conflict();
        }

        await rows.AddSessionAsync(new SignInDerivedSession
        {
            SessionId = id, LinkId = (await links.ReadAsync(CancellationToken.None))!.LinkId, AttemptId = Guid.NewGuid(), Kind = SignInKind.Open,
            VerifierHash = new string('a', 64), ProtectedReference = "none", ConfirmedUtc = now, SourceEndsUtc = ends, AskedUtc = now,
        });
        await sessions.SignInAsync(http, id, secret);
        return Results.Ok();
    }

    internal async Task<(int ExitCode, string Output, string Error)> CommandAsync(bool terminal, params string[] arguments)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = await KcOwnerCommandLine.RunAsync(
            Host.App.Services, [KcOwnerCommandLine.EmergencyLinkSwitch, .. arguments], output, error, terminal);
        return (exitCode, output.ToString(), error.ToString());
    }

    /// <returns>The value of a new link</returns>
    internal async Task<string> CreateAsync()
    {
        var (exitCode, output, error) = await CommandAsync(terminal: true);
        exitCode.ShouldBe(0, error);
        output.ShouldStartWith(Origin + Marker);
        return output.Trim()[(Origin.Length + Marker.Length)..];
    }

    internal Task<HttpResponseMessage> PresentAsync(string? value, string? cookie = null, string? address = null) =>
        Host.PostAsync("/" + SignInRoutes.Once, new { value }, cookie, address);

    internal async Task<HttpStatusCode> StatusOfAsync(string? value, string? address = null)
    {
        using var response = await PresentAsync(value, address: address);
        return response.StatusCode;
    }

    /// <returns>The cookie of the new session</returns>
    internal async Task<string> UseAsync(string value)
    {
        using var response = await PresentAsync(value);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return AuthTestHost.SessionCookie(response);
    }

    internal async Task<JsonElement> StateAsync(string? cookie)
    {
        using var response = await Host.GetAsync("/api/session", cookie);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    internal async Task<bool> IsSignedInAsync(string? cookie) => (await StateAsync(cookie)).GetProperty("state").GetString() == "SignedIn";

    internal async Task WithAsync(Func<IServiceProvider, Task> action)
    {
        await using var scope = Host.App.Services.CreateAsyncScope();
        await action(scope.ServiceProvider);
    }

    internal async Task<T> ReadAsync<T>(Func<SignInLinkedTestDbContext, Task<T>> read)
    {
        await using var scope = Host.App.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<SignInLinkedTestDbContext>());
    }

    internal Task<List<EmergencyLink>> LinksAsync() =>
        ReadAsync(context => context.Set<EmergencyLink>().AsNoTracking().OrderBy(link => link.CreatedUtc).ToListAsync());

    internal Task<List<OwnerSession>> ActiveAsync(OwnerAuthMethod method) =>
        ReadAsync(context => context.Set<OwnerSession>().AsNoTracking().Where(OwnerSession.ActiveAt(Now)).Where(row => row.AuthMethod == method)
            .ToListAsync());

    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync();
        _house.Dispose();
    }
}
