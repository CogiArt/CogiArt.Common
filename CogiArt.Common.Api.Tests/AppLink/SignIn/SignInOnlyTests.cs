// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>The sign-in-only side against a real source: what it opens, what the source can end and what it cannot.</summary>
[TestFixture]
[Category("Integration")]
public sealed class SignInOnlyTests
{
    private const string SourceSession = "source-session";

    // The shared test database has the key to the library's sessions; an app of this role has no such key.
    private const string DropSessionKey =
        "ALTER TABLE app_sign_in_session DROP CONSTRAINT fk_app_sign_in_session_owner_session_session_id";

    private const string RestoreSessionKey =
        "TRUNCATE app_sign_in_session; ALTER TABLE app_sign_in_session ADD CONSTRAINT " +
        "fk_app_sign_in_session_owner_session_session_id FOREIGN KEY (session_id) REFERENCES owner_session (id) ON DELETE CASCADE";

    private ManualTimeProvider _time = null!;
    private FakeSignInSessions _source = null!;
    private FakeAppSessions _app = null!;
    private WebApplication _sourceHost = null!;
    private SwitchableSourceHandler _wire = null!;
    private AuthTestHost _linked = null!;
    private readonly SourceSaveInterceptor _linkSave = new();
    private SignInTestLink _link = null!;
    private FakeSecurityNotices _notices = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _source = new FakeSignInSessions();
        _source.Living[SourceSession] = new SignInSourceSession(SourceSession, false, Now() + TimeSpan.FromDays(6));
        _app = new FakeAppSessions { Now = Now() };
        _notices = new FakeSecurityNotices();
        _sourceHost = await AppLinkSourceHost.StartAsync(
            new FakeSharedProviders(), new LogCapture(), _time,
            services: services =>
            {
                services.AddDbContext<SignInSourceTestDbContext>(options =>
                    options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
                services.AddSingleton<ISignInSourceSessions>(_source);
                services.AddScoped(provider =>
                    new SignInSourceTestDbContextAccessor(provider.GetRequiredService<SignInSourceTestDbContext>()));
                services.AddCogiArtCommonSignInSource<SignInSourceTestDbContext>();
                // A link paired by root answers only this server.
                services.AddSingleton<IStartupFilter, LoopbackConnectionFilter>();
            },
            map: app =>
            {
                app.MapCogiArtCommonAppLinkSource(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                app.MapCogiArtCommonSignInSource((_, _) => { });
            });
        _link = await SignInTestLink.CreateAsync(_sourceHost);
        _wire = new SwitchableSourceHandler(_sourceHost.GetTestServer().CreateHandler());
        _linked = await StartLinkedAsync(_app);
        await WithLinkedAsync((context, _) => context.Database.ExecuteSqlRawAsync(DropSessionKey));
        await ConnectAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await WithLinkedAsync((context, _) => context.Database.ExecuteSqlRawAsync(RestoreSessionKey));
        await _linked.DisposeAsync();
        await _sourceHost.DisposeAsync();
        _wire.Dispose();
    }

    [Test]
    public async Task A_yes_of_the_source_opens_a_derived_session_in_the_apps_own_store()
    {
        var derived = await SignInAsync();

        derived.Derived.ShouldBeTrue();
        derived.EndsUtc.ShouldBeLessThanOrEqualTo(Now() + TimeSpan.FromDays(6));
    }

    [Test]
    public async Task After_an_emergency_way_at_the_source_an_app_that_can_opens_a_restricted_session_until_a_normal_sign_in()
    {
        _app.AcceptsRestricted = true;
        _source.Living[SourceSession] = _source.Living[SourceSession] with { Restricted = true, StartedUtc = Now() };

        var derived = await SignInAsync();

        _app.Restricted.ShouldContain(derived.Id);
        (await HoldsAsync(derived.Id, isDerived: true)).ShouldBeTrue();

        _source.SignedInNormally = true;
        _time.Advance(TimeSpan.FromMinutes(5));

        (await HoldsAsync(derived.Id, isDerived: true)).ShouldBeFalse();
    }

    [Test]
    public async Task An_app_that_cannot_hold_an_emergency_sign_in_opens_nothing_with_it()
    {
        _source.Living[SourceSession] = _source.Living[SourceSession] with { Restricted = true, StartedUtc = Now() };
        var client = _linked.App.GetTestClient();
        var (start, cookie) = await StartAsync(client);
        var answer = await ApproveAsync(start);

        using var finished = await FinishAsync(client, start, answer, cookie);

        answer.Restricted.ShouldBeTrue();
        finished.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await finished.Content.ReadFromJsonAsync<SignInRefusal>())!.Reason.ShouldBe(SignInFinishReasons.StartAgain);
        _app.Rows.ShouldBeEmpty();
    }

    [Test]
    public async Task On_a_server_the_house_page_is_https_and_the_return_origin_is_the_public_one()
    {
        await using var server = await StartLinkedAsync(_app, onServer: true);
        await ConnectAsync<SignInOnlyTestDbContext>(server.App.Services);
        await AttestAsync(server, _link.Id);
        var client = server.App.GetTestClient();

        var (start, cookie) = await StartAsync(client);
        using var source = await client.GetAsync(SignInRoutes.SourceName);

        start.HousePage.ShouldBe("https://source.example.com/allow");
        cookie.ShouldStartWith($"__Host-kc_signin_{_link.Id:N}_{start.AttemptId:N}=");
        (await source.Content.ReadFromJsonAsync<SignInSourceName>())!.ReturnOrigin.ShouldBe("https://app.example.test");
    }

    [TestCase("https://elsewhere.example", "cross-site")]
    [TestCase("https://neighbour.example.test", "same-site")]
    [TestCase("https://neighbour.example.test", null)]
    [TestCase(null, "same-site")]
    [TestCase(null, "cross-site")]
    [TestCase("http://app.example.test", null)]
    [TestCase("null", null)]
    public async Task On_a_server_a_page_of_another_origin_neither_starts_nor_finishes(string? origin, string? fetchSite)
    {
        _app.TakesProofOfHouse = true;
        await using var server = await StartLinkedAsync(_app, onServer: true, originRule: true);
        await ConnectAsync<SignInOnlyTestDbContext>(server.App.Services);
        await AttestAsync(server, _link.Id);
        var client = server.App.GetTestClient();
        var own = await _app.OpenOwnAsync();
        var (start, cookie) = await StartAsync(client);
        var answer = await ApproveAsync(start);

        foreach (var route in new[] { SignInRoutes.Start, SignInRoutes.FreshStart, SignInRoutes.Finish })
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, route)
            {
                Content = JsonContent.Create(new { attemptId = start.AttemptId, release = answer.Release }),
            };
            message.Headers.Add(HeaderNames.Cookie, $"{cookie}; {FakeAppSessions.Cookie}={own}");
            if (origin is not null)
            {
                message.Headers.Add(HeaderNames.Origin, origin);
            }

            if (fetchSite is not null)
            {
                message.Headers.Add("Sec-Fetch-Site", fetchSite);
            }

            using var refused = await client.SendAsync(message);
            refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden, route);
            refused.Headers.Contains(HeaderNames.SetCookie).ShouldBeFalse();
        }

        // Nothing was used up: the app's own page still finishes.
        using var finished = await FinishAsync(client, start, answer, cookie);
        finished.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task An_app_with_the_sign_in_only_is_paired_by_root_and_signs_in_over_the_new_link()
    {
        var earlier = await SignInAsync();
        string code;
        await using (var scope = _sourceHost.Services.CreateAsyncScope())
        {
            code = (await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
                .OfferPairingAsync(LinkedAppProbe.AppName, "http://127.0.0.1:5100", CancellationToken.None)).Created!.Code;
        }

        _source.CredentialVersion = 500;
        var messages = new StringWriter();
        (await KcPairingCommandLine.RunAsync(
            _linked.App.Services, [KcPairingCommandLine.LinkSwitch], new StringReader(AppLinkPairingCodeLine.Write(code)),
            TextWriter.Null, messages, inputIsRedirected: true, outputIsPipe: false))
            .ShouldBe(KcPairingCommandLine.SucceededExitCode, messages.ToString());

        await WithLinkedAsync(async (context, _) =>
        {
            var source = await context.Set<AppLinkSource>().AsNoTracking().SingleAsync();
            source.State.ShouldBe(AppLinkLinkState.Active);
            source.SameServerLinkId.ShouldBe(source.LinkId);
            source.LinkId.ShouldNotBe(_link.Id);
            var state = await context.Set<SignInOwnSignOutState>().AsNoTracking().SingleAsync();
            state.LinkId.ShouldBe(source.LinkId);
            state.CredentialVersion.ShouldBe(500);
        });
        (await HoldsAsync(earlier.Id, isDerived: true)).ShouldBeFalse();
        (await HoldsAsync((await SignInAsync()).Id, isDerived: true)).ShouldBeTrue();
    }

    [Test]
    public async Task Linking_an_app_without_ai_on_an_older_database_leaves_the_code_unused()
    {
        string code;
        await using (var scope = _sourceHost.Services.CreateAsyncScope())
        {
            code = (await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
                .OfferPairingAsync(LinkedAppProbe.AppName, "http://127.0.0.1:5100", CancellationToken.None)).Created!.Code;
        }

        var calls = 0;
        _wire.Before = _ =>
        {
            calls++;
            return Task.CompletedTask;
        };
        await WithLinkedAsync(async (context, _) => await context.Database.ExecuteSqlRawAsync(
            "ALTER TABLE app_link_source RENAME COLUMN same_server_link_id TO same_server_link_id_aside"));
        try
        {
            var messages = new StringWriter();
            (await KcPairingCommandLine.RunAsync(
                _linked.App.Services, [KcPairingCommandLine.LinkSwitch], new StringReader(AppLinkPairingCodeLine.Write(code)),
                TextWriter.Null, messages, inputIsRedirected: true, outputIsPipe: false))
                .ShouldBe(KcPairingCommandLine.NotReadyExitCode, messages.ToString());
            calls.ShouldBe(0);
        }
        finally
        {
            await WithLinkedAsync(async (context, _) => await context.Database.ExecuteSqlRawAsync(
                "ALTER TABLE app_link_source RENAME COLUMN same_server_link_id_aside TO same_server_link_id"));
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task On_a_server_the_sign_in_runs_only_over_a_link_attested_as_same_server(bool attestedForAnotherLink)
    {
        await using var server = await StartLinkedAsync(_app, onServer: true);
        await ConnectAsync<SignInOnlyTestDbContext>(server.App.Services);
        if (attestedForAnotherLink)
        {
            await AttestAsync(server, Guid.NewGuid());
        }

        using var refused = SameOrigin(SignInRoutes.Start);
        using var no = await server.App.GetTestClient().SendAsync(refused);
        no.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        await AttestAsync(server, _link.Id);
        await SignInAsync(server.App.GetTestClient());
    }

    [Test]
    public async Task A_link_marked_revoked_leaves_the_own_session_that_notices_it()
    {
        var own = await _app.OpenOwnAsync();
        var derived = await SignInAsync();
        await WithLinkedAsync((context, _) => context.Set<AppLinkSource>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkLinkState.Revoked)));

        (await HoldsAsync(own, isDerived: false)).ShouldBeTrue();

        (await _app.IsActiveAsync(derived.Id)).ShouldBeFalse();
    }

    [Test]
    public async Task An_app_that_is_a_source_itself_and_has_no_library_accounts_takes_the_sign_in()
    {
        await using var both = await AppLinkSourceHost.StartAsync<SignInOnlySourceTestDbContext>(
            new FakeSharedProviders(), time: _time,
            services: services =>
            {
                services.AddSingleton<ISignInAppSessions>(_app);
                services.AddSingleton<IAppSessionRestriction>(_app);
                PointAtTheSource(services);
            },
            configure: options => options.AppLink.SignInOnlyEnabled = true,
            map: host =>
            {
                host.MapCogiArtCommonAppLinkSource(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                host.MapCogiArtCommonSignInOnly((_, _) => { });
            });
        await ConnectAsync<SignInOnlySourceTestDbContext>(both.Services);
        using var client = both.GetTestClient();

        await SignInAsync(client);
        using var owner = both.GetTestClient();
        owner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        using var code = await owner.PostAsync(AppLinkRoutes.Codes, null);

        code.IsSuccessStatusCode.ShouldBeTrue();
    }

    [Test]
    public async Task An_app_that_registers_no_restriction_of_its_sessions_does_not_start()
    {
        var refused = await Should.ThrowAsync<OptionsValidationException>(() => StartLinkedAsync(_app, withRestriction: false));

        refused.Failures.ShouldBe([KcAppLinkOptions.SignInOnlyWithoutRestrictionMessage]);
        await using var started = await StartLinkedAsync(_app);
    }

    [Test]
    public async Task A_restricted_session_of_the_app_is_refused_on_the_owner_routes_of_the_library()
    {
        await using var both = await AppLinkSourceHost.StartAsync<SignInOnlySourceTestDbContext>(
            new FakeSharedProviders(), time: _time,
            services: services =>
            {
                services.AddSingleton<ISignInAppSessions>(_app);
                services.AddSingleton<IAppSessionRestriction>(_app);
                PointAtTheSource(services);
            },
            configure: options => options.AppLink.SignInOnlyEnabled = true,
            map: host =>
            {
                host.MapCogiArtCommonAppLinkSource(
                    TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
                host.MapCogiArtCommonSignInOnly((_, _) => { });
            });
        using var owner = both.GetTestClient();
        var session = await _app.OpenOwnAsync();
        owner.DefaultRequestHeaders.Add(TestOwnerAuthenticationHandler.Header, "1");
        owner.DefaultRequestHeaders.Add("Sec-Fetch-Site", "same-origin");
        owner.DefaultRequestHeaders.Add("Cookie", $"{FakeAppSessions.Cookie}={session}");

        using var before = await owner.PostAsync(AppLinkRoutes.Codes, null);
        _app.Restricted.Add(session);
        using var refused = await owner.PostAsync(AppLinkRoutes.Codes, null);
        using var read = await owner.GetAsync(AppLinkRoutes.Clients);

        before.IsSuccessStatusCode.ShouldBeTrue(before.ToString());
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        refused.Headers.GetValues(KcRecoveryRestriction.HeaderName).ShouldBe([KcRecoveryRestriction.HeaderValue]);
        read.IsSuccessStatusCode.ShouldBeTrue();
    }

    [Test]
    public async Task A_link_revoked_at_the_source_ends_derived_sessions_only_and_nothing_starts_again()
    {
        var own = await _app.OpenOwnAsync();
        var derived = await SignInAsync();
        await WithSourceAsync(context => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked)));
        _time.Advance(SignInLimits.StatusInterval);

        (await HoldsAsync(own, isDerived: false)).ShouldBeTrue();

        (await _app.IsActiveAsync(derived.Id)).ShouldBeFalse();
        (await _app.IsActiveAsync(own)).ShouldBeTrue();
        using var start = await _linked.PostAsync(SignInRoutes.Start);
        start.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Signing_out_everywhere_at_the_source_ends_own_sessions_once_however_often_it_is_heard()
    {
        await SignInAsync();
        var own = await _app.OpenOwnAsync();
        _time.Advance(TimeSpan.FromMinutes(5));
        _source.SignedOutEverywhereUtc = Now();

        for (var round = 0; round < 4; round++)
        {
            _time.Advance(SignInLimits.StatusInterval);
            await HoldsAsync(Guid.NewGuid(), isDerived: false);
        }

        (await _app.IsActiveAsync(own)).ShouldBeFalse();
        _app.OwnEnds.Count.ShouldBe(1);
    }

    [Test]
    public async Task Disconnecting_needs_no_source_and_leaves_own_sessions()
    {
        var own = await _app.OpenOwnAsync();
        var derived = await SignInAsync();
        await _sourceHost.StopAsync();
        _app.Now = Now().AddSeconds(1);

        await using (var scope = _linked.App.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<SignInOnlyLink>().DisconnectAsync(CancellationToken.None)).ShouldBeTrue();
        }

        (await _app.IsActiveAsync(derived.Id)).ShouldBeFalse();
        (await _app.IsActiveAsync(own)).ShouldBeTrue();
        using var start = await _linked.PostAsync(SignInRoutes.Start);
        start.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task An_emergency_link_opens_a_restricted_session_of_the_app_for_four_hours_and_only_once()
    {
        var value = await CreateLinkAsync();

        var session = await UseLinkAsync(value);

        session.EndsUtc.ShouldBe(Now() + EmergencyLinkRules.SessionLifetime);
        _app.Restricted.ShouldContain(session.Id);
        _app.LinksCreated.Count.ShouldBe(1);
        (await PresentAsync(value)).ShouldBe(HttpStatusCode.Conflict);
        (await HoldsAsync(session.Id, isDerived: false)).ShouldBeTrue();
        _time.Advance(EmergencyLinkRules.SessionLifetime);
        (await HoldsAsync(session.Id, isDerived: false)).ShouldBeFalse();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_library_ends_the_session_at_its_time_and_before_its_time_also_when_the_app_forgets_to(bool clockTurnedBack)
    {
        var session = await UseLinkAsync(await CreateLinkAsync());
        _app.MissesEmergencyEnd = true;

        _time.Advance(clockTurnedBack ? TimeSpan.FromMinutes(-1) : EmergencyLinkRules.SessionLifetime);

        (await _app.IsActiveAsync(session.Id)).ShouldBeTrue();
        (await HoldsAsync(session.Id, isDerived: true)).ShouldBeFalse();
        _time.Advance(clockTurnedBack ? TimeSpan.FromMinutes(2) : -EmergencyLinkRules.SessionLifetime);
        (await HoldsAsync(session.Id, isDerived: true)).ShouldBeFalse();
    }

    [TestCase("time")]
    [TestCase("revoke-all")]
    [TestCase("signed out everywhere")]
    [TestCase("disconnected")]
    public async Task Every_end_reaches_the_session_also_when_the_app_calls_it_its_own_and_no_longer_accepts_any(string end)
    {
        var session = await UseLinkAsync(await CreateLinkAsync());
        (await HoldsAsync(session.Id, isDerived: false)).ShouldBeTrue();
        (_app.EmergencyIsNotTold, _app.AcceptsEmergencyLink, _app.MissesEmergencyEnd) = (true, false, true);

        switch (end)
        {
            case "time":
                _time.Advance(EmergencyLinkRules.SessionLifetime);
                break;
            case "revoke-all":
                (await CommandAsync(end)).ExitCode.ShouldBe(0);
                break;
            case "signed out everywhere":
                _time.Advance(TimeSpan.FromMinutes(5));
                _source.SignedOutEverywhereUtc = Now();
                _time.Advance(TimeSpan.FromMinutes(2));
                break;
            default:
                await using (var scope = _linked.App.Services.CreateAsyncScope())
                {
                    await scope.ServiceProvider.GetRequiredService<SignInOnlyLink>().DisconnectAsync(CancellationToken.None);
                }

                break;
        }

        (await HoldsAsync(session.Id, isDerived: false)).ShouldBeFalse();
    }

    [Test]
    public async Task A_link_the_app_opened_no_session_for_stays_ended_when_a_newer_one_came_meanwhile()
    {
        var value = await CreateLinkAsync();
        var newer = string.Empty;
        _app.RefusesEmergency = true;
        _app.BeforeEmergencyIsStored = async () => newer = await CreateLinkAsync();
        (await PresentAsync(value)).ShouldBe(HttpStatusCode.Conflict);
        (_app.RefusesEmergency, _app.BeforeEmergencyIsStored) = (false, null);

        (await PresentAsync(value)).ShouldBe(HttpStatusCode.Conflict);
        (await PresentAsync(newer)).ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_session_whose_link_is_not_known_ends()
    {
        var session = await UseLinkAsync(await CreateLinkAsync());
        await WithLinkedAsync((context, _) => context.Set<EmergencyLink>().ExecuteDeleteAsync());

        (await HoldsAsync(session.Id, isDerived: false)).ShouldBeFalse();
        (await _app.IsActiveAsync(session.Id)).ShouldBeFalse();
    }

    [Test]
    public async Task Revoke_all_ends_the_open_link_and_the_session_and_leaves_own_ones()
    {
        var own = await _app.OpenOwnAsync();
        var session = await UseLinkAsync(await CreateLinkAsync());
        var open = await CreateLinkAsync();
        _app.MissesEmergencyEnd = true;

        var (exitCode, _, _) = await CommandAsync("revoke-all");

        exitCode.ShouldBe(0);
        (await HoldsAsync(session.Id, isDerived: false)).ShouldBeFalse();
        (await HoldsAsync(own, isDerived: false)).ShouldBeTrue();
        (await PresentAsync(open)).ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Revoke_all_run_again_after_it_stopped_between_the_rows_and_the_sessions_ends_the_session()
    {
        var session = await UseLinkAsync(await CreateLinkAsync());
        _app.BreaksNextEmergencyEnd = true;
        (await CommandAsync("revoke-all")).ExitCode.ShouldBe(KcOwnerCommandLine.FailedExitCode);
        (await _app.IsActiveAsync(session.Id)).ShouldBeTrue();

        (await CommandAsync("revoke-all")).ExitCode.ShouldBe(KcOwnerCommandLine.SucceededExitCode);

        (await _app.IsActiveAsync(session.Id)).ShouldBeFalse();
    }

    [Test]
    public async Task A_new_link_ends_the_open_one_and_its_use_ends_the_earlier_session()
    {
        var first = await UseLinkAsync(await CreateLinkAsync());
        var open = await CreateLinkAsync();
        var latest = await CreateLinkAsync();
        (await PresentAsync(open)).ShouldBe(HttpStatusCode.Conflict);
        (await HoldsAsync(first.Id, isDerived: false)).ShouldBeTrue();

        var second = await UseLinkAsync(latest);

        (await HoldsAsync(first.Id, isDerived: false)).ShouldBeFalse();
        (await HoldsAsync(second.Id, isDerived: false)).ShouldBeTrue();
    }

    [Test]
    public async Task When_the_app_opens_no_session_the_link_can_be_used_again()
    {
        var value = await CreateLinkAsync();
        _app.RefusesEmergency = true;
        (await PresentAsync(value)).ShouldBe(HttpStatusCode.Conflict);
        _app.RefusesEmergency = false;

        (await PresentAsync(value)).ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Signed_out_everywhere_at_the_source_ends_the_session_and_a_link_from_before_and_a_new_link_works()
    {
        _time.Advance(TimeSpan.FromMinutes(5));
        var session = await UseLinkAsync(await CreateLinkAsync());
        (await HoldsAsync(session.Id, isDerived: false)).ShouldBeTrue();
        var open = await CreateLinkAsync();
        _time.Advance(TimeSpan.FromMinutes(5));
        _source.SignedOutEverywhereUtc = Now();
        _time.Advance(TimeSpan.FromMinutes(2));

        (await HoldsAsync(session.Id, isDerived: false)).ShouldBeFalse();
        (await PresentAsync(open)).ShouldBe(HttpStatusCode.Conflict);
        (await HoldsAsync((await UseLinkAsync(await CreateLinkAsync())).Id, isDerived: false)).ShouldBeTrue();
    }

    [Test]
    public async Task A_source_that_cannot_be_reached_or_refuses_the_token_leaves_the_session_of_an_emergency_link()
    {
        var session = await UseLinkAsync(await CreateLinkAsync());
        foreach (var status in new[] { HttpStatusCode.BadGateway, HttpStatusCode.Unauthorized })
        {
            _wire.Instead = _ => new HttpResponseMessage(status);
            _time.Advance(TimeSpan.FromMinutes(5));

            (await HoldsAsync(session.Id, isDerived: false)).ShouldBeTrue(status.ToString());
        }
    }

    [Test]
    public async Task A_link_revoked_at_the_source_ends_the_session_and_a_new_link_works()
    {
        var session = await UseLinkAsync(await CreateLinkAsync());
        await WithLinkedAsync((context, _) => context.Set<AppLinkSource>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkLinkState.Revoked)));

        (await HoldsAsync(session.Id, isDerived: false)).ShouldBeFalse();
        (await HoldsAsync((await UseLinkAsync(await CreateLinkAsync())).Id, isDerived: false)).ShouldBeTrue();
    }

    [Test]
    public async Task The_session_of_an_emergency_link_gets_no_proof_also_when_the_app_calls_it_its_own_and_unrestricted()
    {
        (_app.TakesProofOfHouse, _app.EmergencyIsUnrestricted) = (true, true);
        var session = await UseLinkAsync(await CreateLinkAsync());
        (_app.EmergencyIsNotTold, _app.EmergencyIsNotFound) = (true, true);
        var calls = 0;
        _wire.Before = _ => Task.FromResult(++calls);

        using var message = new HttpRequestMessage(HttpMethod.Post, SignInRoutes.FreshStart);
        message.Headers.Add(HeaderNames.Cookie, $"{FakeAppSessions.Cookie}={session.Id}");
        message.Headers.Add("Sec-Fetch-Site", "same-origin");
        using var start = await _linked.App.GetTestClient().SendAsync(message);

        start.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await start.Content.ReadAsStringAsync()).ShouldBe("{\"reason\":\"restricted\"}");
        calls.ShouldBe(0);
        await WithLinkedAsync(async (_, services) =>
            (await services.GetRequiredService<ISignInLinkedSessions>().ConfirmAtSourceAsync(session.Id, Now())).ShouldBeFalse());
        (await _app.IsFreshAsync(session.Id)).ShouldBeFalse();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_sign_in_at_the_source_takes_the_place_of_the_session_of_an_emergency_link(bool restricted)
    {
        _app.AcceptsRestricted = true;
        _source.Living[SourceSession] = _source.Living[SourceSession] with { Restricted = restricted, StartedUtc = Now() };
        var emergency = await UseLinkAsync(await CreateLinkAsync());
        var client = _linked.App.GetTestClient();
        var (start, cookie) = await StartAsync(client);
        var answer = await ApproveAsync(start);

        using var finished = await FinishAsync(client, start, answer, $"{cookie}; {FakeAppSessions.Cookie}={emergency.Id}");

        finished.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _app.IsActiveAsync(emergency.Id)).ShouldBeFalse();
        var derived = _app.Rows.Single(row => row.Derived);
        (await HoldsAsync(derived.Id, isDerived: true)).ShouldBeTrue();
        _app.Restricted.Contains(derived.Id).ShouldBe(restricted);
    }

    [Test]
    public async Task The_use_is_a_notice_that_only_an_unrestricted_session_reads_and_confirms()
    {
        var emergency = await UseLinkAsync(await CreateLinkAsync());
        var own = await _app.OpenOwnAsync();
        foreach (var cookie in new[] { null, $"{FakeAppSessions.Cookie}={emergency.Id}" })
        {
            using var refused = await _linked.GetAsync("/" + SignInRoutes.OnceNotices, cookie);
            refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using var list = await _linked.GetAsync("/" + SignInRoutes.OnceNotices, $"{FakeAppSessions.Cookie}={own}");
        var id = JsonDocument.Parse(await list.Content.ReadAsStringAsync()).RootElement.EnumerateArray().Single().GetProperty("id").GetString()!;
        var seen = "/" + SignInRoutes.OnceNoticeSeen.Replace("{id:guid}", id);
        using var refusedSeen = await _linked.PostAsync(seen, cookie: $"{FakeAppSessions.Cookie}={emergency.Id}");
        refusedSeen.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var confirmed = await _linked.PostAsync(seen, cookie: $"{FakeAppSessions.Cookie}={own}");
        confirmed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_frame_around_an_app_with_sessions_of_its_own_does_not_confirm_the_notice()
    {
        const string frame = "http://localhost:5600";
        await UseLinkAsync(await CreateLinkAsync());
        var cookie = $"{FakeAppSessions.Cookie}={await _app.OpenOwnAsync()}";
        using var list = await _linked.GetAsync("/" + SignInRoutes.OnceNotices, cookie);
        var id = JsonDocument.Parse(await list.Content.ReadAsStringAsync()).RootElement.EnumerateArray().Single().GetProperty("id").GetString()!;
        var seen = "/" + SignInRoutes.OnceNoticeSeen.Replace("{id:guid}", id);
        await using var framed = await StartLinkedAsync(_app, frameOrigins: [frame]);

        async Task<HttpResponseMessage> PostFromAsync(string origin)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, seen);
            message.Headers.Add(HeaderNames.Cookie, cookie);
            message.Headers.Add(HeaderNames.Origin, origin);
            message.Headers.Add("Sec-Fetch-Site", "same-origin");
            return await framed.Client.SendAsync(message);
        }

        using var refused = await PostFromAsync(frame);
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        refused.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
        using var confirmed = await PostFromAsync("http://localhost");
        confirmed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCase(false, true, EmergencyLinkAppOwner.NotSupported)]
    [TestCase(true, false, EmergencyLinkCreation.NotAtHouse)]
    public async Task An_app_that_cannot_hold_the_session_or_has_a_door_of_its_own_gives_no_link(bool accepts, bool fromHouse, string reason)
    {
        (_app.AcceptsEmergencyLink, _app.ComesFromHouse) = (accepts, fromHouse);

        var (exitCode, output, error) = await CommandAsync();

        exitCode.ShouldBe(EmergencyLinkCommand.NotPossibleExitCode);
        output.ShouldBeEmpty();
        error.ShouldContain(reason);
    }

    [Test]
    public async Task Disconnecting_ends_the_session_of_an_emergency_link_at_once_and_leaves_own_ones()
    {
        var own = await _app.OpenOwnAsync();
        var session = await UseLinkAsync(await CreateLinkAsync());

        await using (var scope = _linked.App.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<SignInOnlyLink>().DisconnectAsync(CancellationToken.None)).ShouldBeTrue();
        }

        (await _app.IsActiveAsync(session.Id)).ShouldBeFalse();
        (await HoldsAsync(session.Id, isDerived: false)).ShouldBeFalse();
        (await _app.IsActiveAsync(own)).ShouldBeTrue();
    }

    private async Task<string> CreateLinkAsync()
    {
        _app.AcceptsEmergencyLink = true;
        var (exitCode, output, error) = await CommandAsync();
        exitCode.ShouldBe(0, error);
        return output.Trim().Split(EmergencyLinkRules.Fragment)[1];
    }

    private async Task<(int ExitCode, string Output, string Error)> CommandAsync(params string[] arguments)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = await KcOwnerCommandLine.RunAsync(
            _linked.App.Services, [KcOwnerCommandLine.EmergencyLinkSwitch, .. arguments], output, error, outputIsTerminal: true);
        return (exitCode, output.ToString(), error.ToString());
    }

    private async Task<HttpStatusCode> PresentAsync(string value)
    {
        _app.Now = Now();
        using var response = await _linked.PostAsync("/" + SignInRoutes.Once, new { value });
        return response.StatusCode;
    }

    private async Task<FakeAppSession> UseLinkAsync(string value)
    {
        (await PresentAsync(value)).ShouldBe(HttpStatusCode.NoContent);
        return _app.Rows.Last(row => row.Emergency);
    }

    [Test]
    public async Task The_role_neither_counts_as_connected_nor_guards_the_librarys_sessions()
    {
        await using var scope = _linked.App.Services.CreateAsyncScope();

        scope.ServiceProvider.GetService<IAppLinkUpstreamState>().ShouldBeNull();
        scope.ServiceProvider.GetServices<IOwnerSessionGate>().ShouldBeEmpty();
    }

    [Test]
    public async Task Without_the_apps_sessions_the_app_does_not_start()
    {
        var failure = await Should.ThrowAsync<AggregateException>(() => StartLinkedAsync(app: null));

        failure.ToString().ShouldContain(nameof(ISignInAppSessions));
    }

    private static async Task AttestAsync(AuthTestHost host, Guid linkId)
    {
        await using var scope = host.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SignInOnlyTestDbContext>().Set<AppLinkSource>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.SameServerLinkId, linkId));
    }

    [Test]
    public async Task Disconnecting_while_the_link_is_rewritten_reads_again_and_ends_the_derived_session()
    {
        var derived = await SignInAsync();
        _linkSave.Before(() => WithLinkedAsync((context, _) => context.Set<AppLinkSource>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.LinkId, Guid.NewGuid()))));

        await using (var scope = _linked.App.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<SignInOnlyLink>().DisconnectAsync(CancellationToken.None)).ShouldBeTrue();
        }

        await WithLinkedAsync(async (context, _) => (await context.Set<AppLinkSource>().AnyAsync()).ShouldBeFalse());
        (await HoldsAsync(derived.Id, isDerived: true)).ShouldBeFalse();
    }

    [Test]
    public async Task Disconnecting_a_link_that_is_gone_meanwhile_still_ends_what_came_with_it()
    {
        var own = await _app.OpenOwnAsync();
        var derived = await SignInAsync();
        var emergency = await UseLinkAsync(await CreateLinkAsync());
        _linkSave.Before(() => WithLinkedAsync((context, _) => context.Set<AppLinkSource>().ExecuteDeleteAsync()));

        await using (var scope = _linked.App.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<SignInOnlyLink>().DisconnectAsync(CancellationToken.None)).ShouldBeFalse();
        }

        (await _app.IsActiveAsync(derived.Id)).ShouldBeFalse();
        (await _app.IsActiveAsync(emergency.Id)).ShouldBeFalse();
        (await HoldsAsync(emergency.Id, isDerived: false)).ShouldBeFalse();
        (await _app.IsActiveAsync(own)).ShouldBeTrue();
    }

    [Test]
    public async Task Forgetting_after_a_restore_ends_the_emergency_links_and_their_sessions_and_leaves_own_ones()
    {
        var own = await _app.OpenOwnAsync();
        var emergency = await UseLinkAsync(await CreateLinkAsync());
        var open = await CreateLinkAsync();

        await WithLinkedAsync(async (_, services) =>
            (await services.GetRequiredService<AppLinkPairingService>().ForgetSameServerAsync(CancellationToken.None)).ShouldBeTrue());

        (await _app.IsActiveAsync(emergency.Id)).ShouldBeFalse();
        (await HoldsAsync(emergency.Id, isDerived: false)).ShouldBeFalse();
        (await PresentAsync(open)).ShouldBe(HttpStatusCode.Conflict);
        (await _app.IsActiveAsync(own)).ShouldBeTrue();
    }

    [Test]
    public async Task A_first_pairing_beside_another_first_connect_attests_nothing()
    {
        await WithLinkedAsync((context, _) => context.Set<AppLinkSource>().ExecuteDeleteAsync());
        string code = null!;
        await using (var scope = _sourceHost.Services.CreateAsyncScope())
        {
            code = (await scope.ServiceProvider.GetRequiredService<AppLinkSourceService>()
                .OfferPairingAsync(LinkedAppProbe.AppName, "http://127.0.0.1:5100", CancellationToken.None)).Created!.Code;
        }

        _linkSave.Before(() => WithLinkedAsync(async (context, _) =>
        {
            context.Add(new AppLinkSource { Id = AppLinkSource.SingleId, LinkId = Guid.NewGuid(), SourceAddress = AppLinkSourceHost.SourceAddress });
            await context.SaveChangesAsync();
        }));

        await WithLinkedAsync(async (_, services) =>
            (await services.GetRequiredService<AppLinkPairingService>().PairAsync(code, CancellationToken.None))
                .ShouldBe(AppLinkPairingOutcome.ChangedMeanwhile));

        await WithLinkedAsync(async (context, _) =>
            (await context.Set<AppLinkSource>().AsNoTracking().SingleAsync()).SameServerLinkId.ShouldBeNull());
    }

    [Test]
    public async Task Another_number_of_the_credentials_ends_derived_sessions_and_is_told_once()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        var own = await _app.OpenOwnAsync();
        var first = await SignInAsync();
        await WatchAsync();
        _notices.Told.ShouldBeEmpty();
        (await _app.IsActiveAsync(first.Id)).ShouldBeTrue();

        _source.CredentialVersion = 499;
        (await HoldsAsync(first.Id, isDerived: true)).ShouldBeTrue("asked less than a minute ago");
        _time.Advance(SignInLimits.StatusInterval);
        (await HoldsAsync(first.Id, isDerived: true)).ShouldBeFalse();
        _notices.Told.ShouldBeEmpty("a request hands over nothing");
        var changed = Now();
        _time.Advance(SignInLimits.StatusInterval);
        await WatchAsync();
        await WatchAsync();

        (await _app.IsActiveAsync(own)).ShouldBeTrue();
        var told = _notices.Told.ShouldHaveSingleItem();
        told.Kind.ShouldBe(OwnerSecurityNoticeKind.HouseCredentialsChanged);
        told.Name.ShouldBe("Example Source");
        told.OccurredUtc.ShouldBe(changed, TimeSpan.FromMilliseconds(1));
        (await HoldsAsync((await SignInAsync()).Id, isDerived: true)).ShouldBeTrue();
    }

    [Test]
    public async Task A_notice_the_app_did_not_store_comes_again_with_the_same_id()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        await WatchAsync();
        _source.CredentialVersion = 501;
        _notices.Failure = new IOException("full");
        await WatchAsync();
        await WatchAsync();
        _notices.Failure = null;
        await WatchAsync();
        await WatchAsync();

        _notices.Told.Count.ShouldBe(3);
        _notices.Told.Distinct().ShouldHaveSingleItem();
    }

    [Test]
    public async Task An_app_that_does_not_report_is_not_asked_for_and_gets_no_notice_later()
    {
        _source.CredentialVersion = 500;
        var derived = await SignInAsync();
        _source.CredentialVersion = 501;
        var asked = 0;
        _wire.Before = _ =>
        {
            asked++;
            return Task.CompletedTask;
        };
        await WatchAsync();
        asked.ShouldBe(0);
        _time.Advance(SignInLimits.StatusInterval);

        (await HoldsAsync(derived.Id, isDerived: true)).ShouldBeFalse();

        _app.Reports = true;
        await WatchAsync();
        _notices.Told.ShouldBeEmpty();
    }

    [Test]
    public async Task An_older_source_that_never_named_a_number_changes_nothing()
    {
        _app.Reports = true;
        var derived = await SignInAsync();

        await RoundsAsync(30);

        (await _app.IsActiveAsync(derived.Id)).ShouldBeTrue();
        _notices.Told.ShouldBeEmpty();
    }

    [Test]
    public async Task A_source_that_no_longer_names_the_number_is_told_after_an_hour_and_ends_no_session()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        var derived = await SignInAsync();
        await WatchAsync();
        _source.CredentialVersion = null;
        await RoundsAsync(12);
        _notices.Told.ShouldBeEmpty();

        await RoundsAsync(5);

        (await _app.IsActiveAsync(derived.Id)).ShouldBeTrue();
        var told = _notices.Told.ShouldHaveSingleItem();
        told.Kind.ShouldBe(OwnerSecurityNoticeKind.HouseCredentialsNotNamed);
        told.Name.ShouldBe("Example Source");

        _source.CredentialVersion = 501;
        await RoundsAsync(2);
        _notices.Told.Skip(1).Select(notice => notice.Kind)
            .ShouldBe([OwnerSecurityNoticeKind.HouseCredentialsChanged, OwnerSecurityNoticeKind.HouseReachableAgain]);
        (await _app.IsActiveAsync(derived.Id)).ShouldBeFalse();
    }

    [Test]
    public async Task The_reason_of_a_silence_stays_with_its_notice()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        await WatchAsync();
        _source.CredentialVersion = null;
        _notices.Failure = new IOException("full");
        await RoundsAsync(13);
        _wire.Instead = _ => throw new HttpRequestException("down");
        _notices.Failure = null;

        await RoundsAsync(3);

        _notices.Told.Count.ShouldBe(2);
        _notices.Told.Distinct().ShouldHaveSingleItem().Kind.ShouldBe(OwnerSecurityNoticeKind.HouseCredentialsNotNamed);
    }

    [Test]
    public async Task A_source_that_comes_back_without_the_number_is_told_as_that_and_not_as_reachable_again()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        await WatchAsync();
        _wire.Instead = _ => throw new HttpRequestException("down");
        await RoundsAsync(14);
        _wire.Instead = null;
        _source.CredentialVersion = null;

        await RoundsAsync(3);

        _notices.Told.Select(told => told.Kind)
            .ShouldBe([OwnerSecurityNoticeKind.HouseUnreachable, OwnerSecurityNoticeKind.HouseCredentialsNotNamed]);
        _notices.Told[1].Id.ShouldNotBe(_notices.Told[0].Id);
        _source.CredentialVersion = 500;
        await RoundsAsync(2);
        _notices.Told.Count.ShouldBe(3);
        _notices.Told[2].Kind.ShouldBe(OwnerSecurityNoticeKind.HouseReachableAgain);
    }

    [Test]
    public async Task A_link_ended_at_the_source_is_told_with_one_id_until_taken_also_without_the_link()
    {
        _app.Reports = true;
        await WatchAsync();
        await RevokeAtSourceAsync();
        _notices.Failure = new IOException("full");
        await WatchAsync();
        var ended = Now();
        _time.Advance(SignInLimits.HouseQuestionInterval);
        await WatchAsync();
        await WithLinkedAsync((context, _) => context.Set<AppLinkSource>().ExecuteDeleteAsync());
        _notices.Failure = null;
        await RoundsAsync(3);

        _notices.Told.Count.ShouldBe(3);
        var told = _notices.Told.Distinct().ShouldHaveSingleItem();
        told.Kind.ShouldBe(OwnerSecurityNoticeKind.HouseLinkEnded);
        told.Name.ShouldBe("Example Source");
        told.OccurredUtc.ShouldBe(ended, TimeSpan.FromMilliseconds(1));
    }

    [Test]
    public async Task A_link_whose_end_the_finish_of_a_sign_in_hears_is_told()
    {
        _app.Reports = true;
        var client = _linked.App.GetTestClient();
        var (start, cookie) = await StartAsync(client);
        var answer = await ApproveAsync(start);
        await RevokeAtSourceAsync();

        using var finished = await FinishAsync(client, start, answer, cookie);
        finished.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await WatchAsync();

        _notices.Told.ShouldHaveSingleItem().Kind.ShouldBe(OwnerSecurityNoticeKind.HouseLinkEnded);
    }

    [Test]
    public async Task A_link_that_ended_before_its_first_answer_is_told()
    {
        _app.Reports = true;
        var own = await _app.OpenOwnAsync();
        _source.SignedOutEverywhereUtc = Now().AddMinutes(-1);
        await RevokeAtSourceAsync();

        await RoundsAsync(2);

        _notices.Told.ShouldHaveSingleItem().Kind.ShouldBe(OwnerSecurityNoticeKind.HouseLinkEnded);
        (await _app.IsActiveAsync(own)).ShouldBeTrue();
    }

    [Test]
    public async Task The_end_of_a_link_and_its_notice_are_stored_together_or_not_at_all()
    {
        _app.Reports = true;
        await WatchAsync();
        await RevokeAtSourceAsync();
        await WithLinkedAsync((context, _) => context.Database.ExecuteSqlRawAsync(
            "ALTER TABLE app_sign_in_own_sign_out ADD CONSTRAINT refuses_the_end CHECK (ended_notice_id IS NULL)"));
        try
        {
            await Should.ThrowAsync<Exception>(WatchAsync);
            await WithLinkedAsync(async (context, _) =>
                (await context.Set<SignInLinkMark>().AsNoTracking().FirstOrDefaultAsync())?.RevokedLinkId.ShouldBeNull());
        }
        finally
        {
            await WithLinkedAsync((context, _) => context.Database.ExecuteSqlRawAsync(
                "ALTER TABLE app_sign_in_own_sign_out DROP CONSTRAINT refuses_the_end"));
        }

        await WatchAsync();
        _notices.Told.ShouldHaveSingleItem().Kind.ShouldBe(OwnerSecurityNoticeKind.HouseLinkEnded);
    }

    [Test]
    public async Task Disconnecting_in_the_app_is_not_told_also_when_the_source_ends_the_link_meanwhile()
    {
        _app.Reports = true;
        await WatchAsync();
        _wire.Before = async _ =>
        {
            _wire.Before = null;
            await RevokeAtSourceAsync();
            await WithLinkedAsync((_, services) => services.GetRequiredService<SignInOnlyLink>().DisconnectAsync(CancellationToken.None));
        };

        await RoundsAsync(3);

        _notices.Told.ShouldBeEmpty();
    }

    [Test]
    public async Task Changes_within_an_hour_end_the_sessions_at_once_and_are_told_as_one()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        await WatchAsync();
        _source.CredentialVersion = 501;
        await WatchAsync();
        _notices.Told.Count.ShouldBe(1);
        var latest = DateTime.MinValue;
        for (var change = 0; change < 2; change++)
        {
            _time.Advance(TimeSpan.FromMinutes(20));
            var derived = await SignInAsync();
            _source.CredentialVersion++;
            latest = Now();
            await WatchAsync();
            (await _app.IsActiveAsync(derived.Id)).ShouldBeFalse();
        }

        _notices.Told.Count.ShouldBe(1);
        _time.Advance(TimeSpan.FromMinutes(19));
        await WatchAsync();
        _notices.Told.Count.ShouldBe(1);
        _time.Advance(TimeSpan.FromMinutes(1));
        await RoundsAsync(2);

        _notices.Told.Count.ShouldBe(2);
        _notices.Told[1].Id.ShouldNotBe(_notices.Told[0].Id);
        _notices.Told[1].OccurredUtc.ShouldBe(latest, TimeSpan.FromMilliseconds(1));
        _time.Advance(TimeSpan.FromHours(2));
        await WatchAsync();
        _notices.Told.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_change_after_a_notice_the_app_may_have_stored_unnoticed_gets_an_id_of_its_own_and_waits()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        await WatchAsync();
        _source.CredentialVersion = 501;
        _notices.Failure = new IOException("answered too late");
        await WatchAsync();
        _notices.Failure = null;
        _time.Advance(SignInLimits.HouseQuestionInterval);
        _source.CredentialVersion = 502;
        await WatchAsync();
        _notices.Told.Count.ShouldBe(1);

        _time.Advance(TimeSpan.FromHours(1));
        await RoundsAsync(2);

        _notices.Told.Count.ShouldBe(2);
        _notices.Told[1].Id.ShouldNotBe(_notices.Told[0].Id);
    }

    [Test]
    public async Task A_sign_in_whose_own_question_brings_the_new_number_goes_through()
    {
        _source.CredentialVersion = 500;
        var earlier = await SignInAsync();
        _source.CredentialVersion = 501;

        var derived = await SignInAsync();

        (await _app.IsActiveAsync(earlier.Id)).ShouldBeFalse();
        (await _app.IsActiveAsync(derived.Id)).ShouldBeTrue();
    }

    [Test]
    public async Task A_new_number_drops_the_sign_ins_begun_before_it()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        var client = _linked.App.GetTestClient();
        var (start, cookie) = await StartAsync(client);
        var answer = await ApproveAsync(start);
        _source.CredentialVersion = 501;
        await WatchAsync();

        using var finished = await FinishAsync(client, start, answer, cookie);

        finished.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        _app.Rows.ShouldBeEmpty();
    }

    [Test]
    public async Task A_sign_out_during_the_question_of_a_start_still_stops_it_when_the_answer_brings_a_new_number()
    {
        _source.CredentialVersion = 500;
        await SignInAsync();
        _source.CredentialVersion = 501;
        _wire.Before = _ => WithLinkedAsync((_, services) => services.GetRequiredService<SignInSessionKeeper>()
            .SigningOutAsync(new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = services }, null));

        using var start = await _linked.PostAsync(SignInRoutes.Start);

        start.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await start.Content.ReadFromJsonAsync<SignInRefusal>())!.Reason.ShouldBe(SignInStartReasons.SignOutPending);
    }

    [Test]
    public async Task Every_open_notice_keeps_the_name_of_its_own_source()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        await WatchAsync();
        _source.CredentialVersion = 501;
        _notices.Failure = new IOException("full");
        await WatchAsync();
        await RevokeAtSourceAsync();
        await WatchAsync();
        _link = await SignInTestLink.CreateAsync(_sourceHost);
        await ConnectAsync("Second Source");
        await WatchAsync();
        _wire.Instead = _ => throw new HttpRequestException("down");
        await RoundsAsync(13);
        _notices.Told.Clear();
        _notices.Failure = null;

        await WatchAsync();

        _notices.Told.Select(told => (told.Kind, told.Name)).ShouldBe(
        [
            (OwnerSecurityNoticeKind.HouseCredentialsChanged, "Example Source"),
            (OwnerSecurityNoticeKind.HouseLinkEnded, "Example Source"),
            (OwnerSecurityNoticeKind.HouseUnreachable, "Second Source"),
        ]);
    }

    [Test]
    public async Task A_change_that_comes_with_the_end_of_the_link_is_told_also_without_the_link()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        await WatchAsync();
        _source.CredentialVersion = 501;
        _notices.Failure = new IOException("full");
        await RevokeAtSourceAsync();
        await WatchAsync();
        await WithLinkedAsync((context, _) => context.Set<AppLinkSource>().ExecuteDeleteAsync());
        _notices.Failure = null;
        await WatchAsync();

        _notices.Told.Count.ShouldBe(4);
        _notices.Told.Distinct().Select(told => (told.Kind, told.Name)).ShouldBe(
            [(OwnerSecurityNoticeKind.HouseCredentialsChanged, "Example Source"), (OwnerSecurityNoticeKind.HouseLinkEnded, "Example Source")]);
    }

    [Test]
    public async Task Another_link_starts_with_its_own_number_and_keeps_the_open_notice()
    {
        _app.Reports = true;
        _source.CredentialVersion = 500;
        await WatchAsync();
        _source.CredentialVersion = 501;
        _notices.Failure = new IOException("full");
        await WatchAsync();
        var other = Guid.NewGuid();

        await WithLinkedAsync((_, services) => services.GetRequiredService<ISignInOwnSignOutRepository>().StartAsync(other, Now()));

        await WithLinkedAsync(async (context, _) =>
        {
            var row = await context.Set<SignInOwnSignOutState>().AsNoTracking().SingleAsync();
            row.LinkId.ShouldBe(other);
            row.CredentialVersion.ShouldBeNull();
            row.ChangeNoticeId.ShouldBe(_notices.Told[0].Id);
        });
    }

    [Test]
    public async Task An_answer_that_another_one_overtook_ends_nothing()
    {
        _source.CredentialVersion = 500;
        var derived = await SignInAsync();
        _source.CredentialVersion = 501;
        _time.Advance(SignInLimits.StatusInterval);
        _wire.Before = _ => WithLinkedAsync((context, _) => context.Set<SignInOwnSignOutState>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.CredentialVersion, 502)));

        (await HoldsAsync(derived.Id, isDerived: true)).ShouldBeTrue();

        await WithLinkedAsync(async (context, _) =>
            (await context.Set<SignInOwnSignOutState>().AsNoTracking().SingleAsync()).CredentialVersion.ShouldBe(502));
    }

    [Test]
    public async Task A_source_that_does_not_answer_for_an_hour_is_told_once_and_so_is_its_return()
    {
        _app.Reports = true;
        await WatchAsync();
        _wire.Instead = _ => throw new HttpRequestException("down");
        await RoundsAsync(12);
        _notices.Told.ShouldBeEmpty();
        _wire.Instead = null;
        await RoundsAsync(1);
        _wire.Instead = _ => throw new HttpRequestException("down");
        await RoundsAsync(12);
        _notices.Told.ShouldBeEmpty("an answer in between starts the hour anew");

        _notices.Failure = new IOException("full");
        await RoundsAsync(2);
        _notices.Failure = null;
        await RoundsAsync(20);
        _notices.Told.Select(told => told.Kind).Distinct().ShouldBe([OwnerSecurityNoticeKind.HouseUnreachable]);
        _notices.Told.Select(told => told.Id).Distinct().ShouldHaveSingleItem();
        _notices.Told.Count.ShouldBe(3);

        _wire.Instead = null;
        _notices.Failure = new IOException("full");
        await RoundsAsync(1);
        _notices.Failure = null;
        await RoundsAsync(3);
        var back = _notices.Told.Skip(3).ToList();
        back.Count.ShouldBe(2);
        back.ShouldAllBe(told => told.Kind == OwnerSecurityNoticeKind.HouseReachableAgain && told.Id == back[0].Id);
        back[0].Id.ShouldNotBe(_notices.Told[0].Id);
    }

    [Test]
    public async Task A_source_that_returns_before_the_silence_was_stored_is_told_in_order()
    {
        _app.Reports = true;
        await WatchAsync();
        _wire.Instead = _ => throw new HttpRequestException("down");
        _notices.Failure = new IOException("full");
        await RoundsAsync(13);
        _notices.Told.Clear();
        _wire.Instead = null;
        _notices.Failure = null;

        await RoundsAsync(2);

        _notices.Told.Select(told => told.Kind)
            .ShouldBe([OwnerSecurityNoticeKind.HouseUnreachable, OwnerSecurityNoticeKind.HouseReachableAgain]);
    }

    [Test]
    public async Task The_background_question_names_no_session_and_no_use()
    {
        _app.Reports = true;
        await SignInAsync();
        string? body = null;
        _wire.Before = async request => body = await request.Content!.ReadAsStringAsync();

        await WatchAsync();

        using var json = JsonDocument.Parse(body.ShouldNotBeNull());
        json.RootElement.GetProperty("sessionReference").ValueKind.ShouldBe(JsonValueKind.Null);
        json.RootElement.GetProperty("used").GetBoolean().ShouldBeFalse();
        json.RootElement.GetProperty("wantsCredentialVersion").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task The_background_question_comes_at_the_start_and_every_five_minutes()
    {
        await EventuallyAsync(() => _app.ReportsAsked == 1);
        for (var minute = 1; minute <= 4; minute++)
        {
            _time.Advance(SignInLimits.StatusInterval);
            await Task.Delay(100);
        }

        _app.ReportsAsked.ShouldBe(1);
        // A round that takes longer than the pause swallows a tick, so there may be more than five.
        for (var minute = 5; minute <= 50 && _app.ReportsAsked < 2; minute++)
        {
            _time.Advance(SignInLimits.StatusInterval);
            await Task.Delay(100);
        }

        _app.ReportsAsked.ShouldBe(2);
    }

    [Test]
    public async Task An_app_that_reports_without_a_way_to_tell_the_owner_does_not_start()
    {
        _app.Reports = true;

        (await Should.ThrowAsync<InvalidOperationException>(() => StartLinkedAsync(_app, takesNotices: false)))
            .Message.ShouldContain(nameof(IOwnerSecurityNotices));
    }

    private static async Task EventuallyAsync(Func<bool> holds)
    {
        for (var attempt = 0; attempt < 100 && !holds(); attempt++)
        {
            await Task.Delay(50);
        }

        holds().ShouldBeTrue();
    }

    private Task RevokeAtSourceAsync() => WithSourceAsync(context => context.Set<AppLinkClient>()
        .ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked)));

    private Task WatchAsync() =>
        WithLinkedAsync((_, services) => services.GetRequiredService<SignInHouseWatch>().RunAsync(CancellationToken.None));

    private async Task RoundsAsync(int count)
    {
        for (var round = 0; round < count; round++)
        {
            await WatchAsync();
        }
    }

    private Task<AuthTestHost> StartLinkedAsync(FakeAppSessions? app, bool onServer = false, bool originRule = false, bool takesNotices = true, bool withRestriction = true,
        IReadOnlyList<string>? frameOrigins = null) =>
        AuthTestHost.StartAsync<SignInOnlyTestDbContext>(
            time: _time,
            serverMode: onServer,
            serverOriginRule: originRule,
            common: options =>
            {
                options.AppLink.SignInOnlyEnabled = true;
                options.Hosting.FrameOrigins = frameOrigins ?? [];
                options.AppLink.SecretPurpose = "tests.app-link.v1";
                options.AppLink.AppName = LinkedAppProbe.AppName;
                options.AppLink.ReturnOrigin = onServer ? null : "http://127.0.0.1:5100";
                if (onServer)
                {
                    options.Hosting.Mode = KcHostingMode.Server;
                    options.Hosting.PublicOrigin = "https://app.example.test";
                    options.Auth.SetupCodeFile = Path.Combine(Path.GetTempPath(), "kc-sign-in-" + Guid.NewGuid().ToString("N"), "code.txt");
                }
            },
            services: services =>
            {
                if (app is not null)
                {
                    services.AddSingleton<ISignInAppSessions>(app);
                    if (withRestriction)
                    {
                        services.AddSingleton<IAppSessionRestriction>(app);
                    }
                }

                if (takesNotices)
                {
                    services.AddSingleton<IOwnerSecurityNotices>(_notices);
                }

                PointAtTheSource(services);
                services.ConfigureDbContext<SignInOnlyTestDbContext>(options => options.AddInterceptors(_linkSave));
            },
            map: host => host.MapCogiArtCommonSignInOnly((_, _) => { }));

    private void PointAtTheSource(IServiceCollection services)
    {
        // The source's name leads to this machine here, as the hosts file makes it on a server.
        services.AddSingleton<AppLinkNameResolver>(new FixedNameResolver());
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
    }

    private Task ConnectAsync(string sourceName = "Example Source") => ConnectAsync<SignInOnlyTestDbContext>(_linked.App.Services, sourceName);

    // Every host protects with keys of its own, so the link is written by the host that reads it.
    private async Task ConnectAsync<TContext>(IServiceProvider app, string sourceName = "Example Source")
        where TContext : DbContext
    {
        await using var scope = app.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var protector = scope.ServiceProvider.GetRequiredService<AppLinkSecretProtector>();
        await context.Set<AppLinkSource>().ExecuteDeleteAsync();
        context.Add(new AppLinkSource
        {
            Id = AppLinkSource.SingleId,
            LinkId = _link.Id,
            SourceAddress = AppLinkSourceHost.SourceAddress,
            SourceName = sourceName,
            ProtectedToken = protector.Protect(Encoding.UTF8.GetBytes(_link.Token)),
            ProtectedLinkKey = protector.Protect(_link.Key),
            State = AppLinkLinkState.Active,
        });
        await context.SaveChangesAsync();
    }

    private Task<FakeAppSession> SignInAsync() => SignInAsync(_linked.App.GetTestClient());

    private async Task<FakeAppSession> SignInAsync(HttpClient linked)
    {
        var (start, cookie) = await StartAsync(linked);
        var answer = await ApproveAsync(start);
        answer.Status.ShouldBe(SignInApproveStatuses.Done);
        using var finished = await FinishAsync(linked, start, answer, cookie);
        finished.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return _app.Rows.Last(row => row.Derived);
    }

    private static async Task<(SignInStartAnswer Start, string Cookie)> StartAsync(HttpClient linked)
    {
        using var begin = SameOrigin(SignInRoutes.Start);
        using var started = await linked.SendAsync(begin);
        started.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (
            (await started.Content.ReadFromJsonAsync<SignInStartAnswer>())!,
            started.Headers.GetValues(HeaderNames.SetCookie).Single().Split(';')[0]);
    }

    private async Task<SignInApproveAnswer> ApproveAsync(SignInStartAnswer start)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, SignInRoutes.Approve)
        {
            Content = JsonContent.Create(new { request = start.Request, way = "browser" }),
        };
        message.Headers.Add(FakeSignInSessions.Header, SourceSession);
        using var client = _sourceHost.GetTestClient();
        using var approved = await client.SendAsync(message);
        return (await approved.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;
    }

    private static async Task<HttpResponseMessage> FinishAsync(
        HttpClient linked, SignInStartAnswer start, SignInApproveAnswer answer, string cookie)
    {
        using var finish = SameOrigin(SignInRoutes.Finish);
        finish.Content = JsonContent.Create(new { attemptId = start.AttemptId, release = answer.Release });
        finish.Headers.Add(HeaderNames.Cookie, cookie);
        return await linked.SendAsync(finish);
    }

    private static HttpRequestMessage SameOrigin(string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        return request;
    }

    private async Task<bool> HoldsAsync(Guid sessionId, bool isDerived)
    {
        await using var scope = _linked.App.Services.CreateAsyncScope();
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = scope.ServiceProvider };
        return await scope.ServiceProvider.GetRequiredService<SignInSessionKeeper>()
            .HoldsAsync(context, sessionId, isDerived, CancellationToken.None);
    }

    private async Task WithLinkedAsync(Func<SignInOnlyTestDbContext, IServiceProvider, Task> action)
    {
        await using var scope = _linked.App.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SignInOnlyTestDbContext>(), scope.ServiceProvider);
    }

    private async Task WithSourceAsync(Func<SignInSourceTestDbContext, Task> action)
    {
        await using var scope = _sourceHost.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<SignInSourceTestDbContext>());
    }

    private DateTime Now() => _time.GetUtcNow().UtcDateTime;
}
