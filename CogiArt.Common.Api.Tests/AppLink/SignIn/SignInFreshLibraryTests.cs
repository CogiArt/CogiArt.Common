// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Devices.Endpoints;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Devices;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>
/// An app with the library's sessions whose owner signs in at the house: what a proof given there opens, what it never opens, and that the
/// house is asked right before a sensitive step. The page of the house is stood in for by its service; its checks have tests of their own.
/// </summary>
[TestFixture]
[Category("Integration")]
public sealed class SignInFreshLibraryTests
{
    private const string HouseSession = "session-1";
    private const string HouseUnreachable = "house-unreachable";
    private const string NoProof = "no-proof";

    private ManualTimeProvider _time = null!;
    private FakeSignInSessions _sessions = null!;
    private WebApplication _house = null!;
    private SignInTestLink _link = null!;
    private SwitchableSourceHandler _wire = null!;
    private AuthTestHost _app = null!;
    private string _cookie = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _sessions = new FakeSignInSessions();
        _sessions.Living[HouseSession] = new SignInSourceSession(HouseSession, false, Now().AddDays(6));
        _house = await AppLinkSourceHost.StartAsync(
            new FakeSharedProviders(), time: _time,
            services: services =>
            {
                services.AddDbContext<SignInSourceTestDbContext>(options =>
                    options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
                services.AddSingleton<ISignInSourceSessions>(_sessions);
                services.AddScoped(provider => new SignInSourceTestDbContextAccessor(provider.GetRequiredService<SignInSourceTestDbContext>()));
                services.AddCogiArtCommonSignInSource<SignInSourceTestDbContext>();
            },
            map: app =>
            {
                app.MapCogiArtCommonAppLinkSource(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                app.MapCogiArtCommonSignInSource((_, _) => { });
            });
        OfferProof(true);
        _link = await SignInTestLink.CreateAsync(_house);
        _wire = new SwitchableSourceHandler(_house.GetTestServer().CreateHandler());
        _app = await StartAppAsync();
        await ConnectAsync();
        _cookie = await SignInAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _app.DisposeAsync();
        await _house.DisposeAsync();
        _wire.Dispose();
    }

    [Test]
    public async Task A_proof_at_the_house_opens_the_sensitive_steps_for_a_quarter_of_an_hour()
    {
        await ShouldRefuseAsync(await CreateTokenAsync(), KcFreshSignIn.HeaderValue);

        await ProveAsync();

        using var created = await CreateTokenAsync();
        created.IsSuccessStatusCode.ShouldBeTrue(await created.Content.ReadAsStringAsync());
        _time.Advance(TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes));
        await ShouldRefuseAsync(await CreateTokenAsync(), KcFreshSignIn.HeaderValue);
    }

    [Test]
    public async Task Disconnecting_needs_the_proof_and_works_with_it()
    {
        await ShouldRefuseAsync(await DisconnectAsync(), KcFreshSignIn.HeaderValue);

        await ProveAsync();

        using var disconnected = await DisconnectAsync();
        disconnected.IsSuccessStatusCode.ShouldBeTrue(await disconnected.Content.ReadAsStringAsync());
    }

    [TestCase(AuthRoutes.Password)]
    [TestCase(AuthRoutes.StepUp)]
    [TestCase(AuthRoutes.TotpEnrolment)]
    [TestCase(AuthRoutes.Totp)]
    [TestCase(AuthRoutes.TotpDisable)]
    [TestCase(AuthRoutes.RecoveryCodes)]
    public async Task The_own_door_stays_closed_also_with_a_proof(string route)
    {
        await ProveAsync();

        await ShouldRefuseAsync(
            await _app.PostAsync("/" + route, new { password = AuthTestHost.Password, code = "123456" }, _cookie), KcFreshSignIn.NotFromHereValue);
    }

    [Test]
    public async Task A_sign_out_everywhere_at_the_house_counts_at_the_next_sensitive_step()
    {
        await ProveAsync();
        _time.Advance(TimeSpan.FromSeconds(1));
        _sessions.SignedOutEverywhereUtc = Now();
        _sessions.Living.Clear();

        using var refused = await CreateTokenAsync();

        refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ActiveSessionsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Without_an_answer_of_the_house_a_sensitive_step_stays_closed_and_says_so()
    {
        await ProveAsync();
        _wire.Instead = _ => throw new HttpRequestException("off");

        await ShouldRefuseAsync(await CreateTokenAsync(), HouseUnreachable);

        _wire.Instead = null;
        using var created = await CreateTokenAsync();
        created.IsSuccessStatusCode.ShouldBeTrue(await created.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task The_house_is_not_asked_for_a_step_that_needs_the_proof_first()
    {
        var calls = 0;
        _wire.Before = _ => Task.FromResult(++calls);

        await ShouldRefuseAsync(await CreateTokenAsync(), KcFreshSignIn.HeaderValue);

        calls.ShouldBe(0);
    }

    [TestCase(OwnerAuthMethod.Linked)]
    [TestCase(OwnerAuthMethod.EmergencyLink)]
    public async Task A_restricted_session_gets_no_proof(OwnerAuthMethod method)
    {
        await WithAppAsync((context, _) => context.Set<OwnerSession>().ExecuteUpdateAsync(set => set
            .SetProperty(session => session.RecoveryRestricted, true).SetProperty(session => session.AuthMethod, method)));

        using var start = await _app.PostAsync("/" + SignInRoutes.FreshStart, cookie: _cookie);

        start.IsSuccessStatusCode.ShouldBeFalse();
        await WithAppAsync(async (context, services) =>
        {
            var id = await context.Set<OwnerSession>().Select(session => session.Id).SingleAsync();
            (await services.GetRequiredService<ISignInLinkedSessions>().ConfirmAtSourceAsync(id, Now())).ShouldBeFalse();
        });
    }

    [Test]
    public async Task A_session_that_became_restricted_or_ended_is_not_confirmed()
    {
        await WithAppAsync(async (context, services) =>
        {
            var sessions = services.GetRequiredService<ISignInLinkedSessions>();
            var id = await context.Set<OwnerSession>().Select(session => session.Id).SingleAsync();
            await context.Set<OwnerSession>().ExecuteUpdateAsync(set => set.SetProperty(session => session.RevokedUtc, Now()));

            (await sessions.ConfirmAtSourceAsync(id, Now())).ShouldBeFalse();
            (await sessions.ConfirmAtSourceAsync(Guid.NewGuid(), Now())).ShouldBeFalse();
        });
    }

    [Test]
    public async Task An_app_whose_owner_does_not_sign_in_at_the_house_takes_no_proof_from_it()
    {
        await WithAppAsync((context, _) => context.Set<OwnerAccount>()
            .ExecuteUpdateAsync(set => set.SetProperty(owner => owner.SignInAtHouse, false)));

        using var start = await _app.PostAsync("/" + SignInRoutes.FreshStart, cookie: _cookie);

        start.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_house_that_gives_no_proof_has_a_reason_of_its_own()
    {
        OfferProof(false);
        (await RefusedStartAsync()).ShouldBe(NoProof);

        await using var scope = _house.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SignInSourceTestDbContext>().Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AllowedSections, "ai-providers"));
        (await RefusedStartAsync()).ShouldBe(SignInStartReasons.NoRight);
    }

    private static async Task ShouldRefuseAsync(HttpResponseMessage response, string value)
    {
        using (response)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, await response.Content.ReadAsStringAsync());
            response.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([value]);
        }
    }

    private Task<HttpResponseMessage> CreateTokenAsync() =>
        _app.PostAsync("/" + McpRoutes.Tokens, new { label = "Editor", confirmed = true }, _cookie);

    private Task<HttpResponseMessage> DisconnectAsync() => _app.SendAsync(HttpMethod.Delete, "/" + AppLinkRoutes.Source, cookie: _cookie);

    private async Task<string> SignInAsync()
    {
        var attempt = await StartAsync(SignInRoutes.Start, null);
        using var message = new HttpRequestMessage(HttpMethod.Post, SignInRoutes.Approve)
        {
            Content = JsonContent.Create(new { request = attempt.Request, way = "browser" }),
        };
        message.Headers.Add(FakeSignInSessions.Header, HouseSession);
        using var approved = await _house.GetTestClient().SendAsync(message);
        var release = (await approved.Content.ReadFromJsonAsync<SignInApproveAnswer>())!.Release!;
        using var finished = await _app.PostAsync("/" + SignInRoutes.Finish, new { attemptId = attempt.AttemptId, release }, attempt.Cookie);
        finished.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return AuthTestHost.SessionCookie(finished);
    }

    private async Task ProveAsync()
    {
        var attempt = await StartAsync(SignInRoutes.FreshStart, _cookie);
        string release;
        await using (var scope = _house.Services.CreateAsyncScope())
        {
            var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            http.Request.Headers[FakeSignInSessions.Header] = HouseSession;
            var answer = await scope.ServiceProvider.GetRequiredService<SignInFreshProofService>()
                .ApproveAsync(http, new SignInApproveInput { Request = attempt.Request, Way = "browser" }, CancellationToken.None);
            release = answer.Release.ShouldNotBeNull();
        }

        using var finished = await _app.PostAsync(
            "/" + SignInRoutes.Finish, new { attemptId = attempt.AttemptId, release }, _cookie + "; " + attempt.Cookie);
        finished.StatusCode.ShouldBe(HttpStatusCode.OK, await finished.Content.ReadAsStringAsync());
    }

    private async Task<SignInAttemptAnswer> StartAsync(string route, string? cookie)
    {
        using var response = await _app.PostAsync("/" + route, cookie: cookie);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var answer = (await response.Content.ReadFromJsonAsync<SignInStartAnswer>())!;
        return new SignInAttemptAnswer(
            answer.AttemptId, answer.Request, response.Headers.GetValues(HeaderNames.SetCookie).Single().Split(';')[0], answer.HousePage);
    }

    private async Task<string> RefusedStartAsync()
    {
        using var response = await _app.PostAsync("/" + SignInRoutes.FreshStart, cookie: _cookie);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        return (await response.Content.ReadFromJsonAsync<SignInRefusal>())!.Reason;
    }

    // Set on the running house: at its start the setting needs the library's sign-in, which this house does without.
    private void OfferProof(bool offered) =>
        _house.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.AppLink.FreshProofEnabled = offered;

    private async Task<int> ActiveSessionsAsync()
    {
        var count = 0;
        await WithAppAsync(async (context, _) => count = await context.Set<OwnerSession>().CountAsync(session => session.RevokedUtc == null));
        return count;
    }

    private Task ConnectAsync() => WithAppAsync(async (context, services) =>
    {
        await services.GetRequiredService<IOwnerAccountRepository>().MarkSignInAtHouseAsync(Now());
        var protector = services.GetRequiredService<AppLinkSecretProtector>();
        context.Add(new AppLinkSource
        {
            Id = AppLinkSource.SingleId, LinkId = _link.Id, SourceAddress = "http://localhost/", SourceName = "House",
            ProtectedToken = protector.Protect(Encoding.UTF8.GetBytes(_link.Token)), ProtectedLinkKey = protector.Protect(_link.Key),
            State = AppLinkLinkState.Active,
        });
        await context.SaveChangesAsync();
    });

    private async Task WithAppAsync(Func<SignInLinkedTestDbContext, IServiceProvider, Task> action)
    {
        await using var scope = _app.App.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SignInLinkedTestDbContext>(), scope.ServiceProvider);
    }

    private DateTime Now() => _time.GetUtcNow().UtcDateTime;

    private Task<AuthTestHost> StartAppAsync() =>
        AuthTestHost.StartAsync<SignInLinkedTestDbContext>(
            time: _time,
            common: options =>
            {
                options.AppLink.ReturnOrigin = "http://127.0.0.1:5100";
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = "tests.llm.v1";
                options.AppLink.LinkedEnabled = true;
                options.AppLink.SecretPurpose = "tests.app-link.v1";
                options.AppLink.AppName = AppLinkLinkedHost.AppName;
                options.AppLink.CheckInterval = TimeSpan.FromDays(30);
                options.Auth.FreshSignInForMcpTokens = true;
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
                options.Devices.Enabled = true;
                KcDevicesOptionsTests.Valid(options.Devices);
                options.Devices.Scopes = [KcDevicesOptionsTests.ValidScope];
            },
            services: services =>
            {
                services.AddOptions<HttpClientFactoryOptions>(AppLinkHttpClientNames.SourceOfThisServer)
                    .PostConfigure<AppLinkThisMachineDialer>((options, dialer) =>
                    {
                        options.HandlerLifetime = Timeout.InfiniteTimeSpan;
                        options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = new ThisMachineStandIn(dialer, _wire));
                    });
                services.PostConfigure<HttpClientFactoryOptions>(AppLinkHttpClientNames.Source, options =>
                {
                    options.HandlerLifetime = Timeout.InfiniteTimeSpan;
                    options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = _wire);
                });
                services.AddCogiArtCommonSignInLinked<SignInLinkedTestDbContext>();
                services.AddSingleton<AppLinkNameResolver>(new FixedNameResolver());
            },
            map: app =>
            {
                app.MapCogiArtCommonSignInLinked((_, _) => { });
                app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName, (_, _) => { });
                app.MapCogiArtCommonDevices();
                app.MapCogiArtCommonAppLinkLinked(KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { });
            });
}
