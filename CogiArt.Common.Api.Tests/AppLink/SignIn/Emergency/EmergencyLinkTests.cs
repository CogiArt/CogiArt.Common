// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn.Emergency;

/// <summary>The use of an emergency link, the session it opens and everything that ends the two.</summary>
[TestFixture]
[Category("Integration")]
public sealed class EmergencyLinkTests
{
    private const int Rounds = 8;

    private EmergencyLinkTestApp _app = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _app = await EmergencyLinkTestApp.StartAsync();
    }

    [TearDown]
    public ValueTask TearDown() => _app.DisposeAsync();

    [Test]
    public async Task A_link_signs_in_once_without_asking_the_house()
    {
        var value = await _app.CreateAsync();

        var state = await _app.StateAsync(await _app.UseAsync(value));

        state.GetProperty("state").GetString().ShouldBe(SessionStates.SignedIn);
        state.GetProperty("signedInVia").GetString().ShouldBe(SessionSignInWays.EmergencyLink);
        state.GetProperty("recoveryRestricted").GetBoolean().ShouldBeTrue();
        (await _app.StatusOfAsync(value)).ShouldBe(HttpStatusCode.Conflict);
        _app.CallsToTheHouse.ShouldBe(0);
    }

    [Test]
    public async Task A_connected_app_uses_the_link_without_the_house_and_asks_it_afterwards()
    {
        await _app.ConnectAsync();
        var cookie = await _app.UseAsync(await _app.CreateAsync());
        _app.CallsToTheHouse.ShouldBe(0);

        (await _app.IsSignedInAsync(cookie)).ShouldBeTrue();

        _app.CallsToTheHouse.ShouldBe(1);
    }

    [Test]
    public async Task Forgetting_after_a_restore_ends_the_links_and_their_session()
    {
        var cookie = await _app.UseAsync(await _app.CreateAsync());
        var open = await _app.CreateAsync();

        await ForgetAsync();

        (await _app.IsSignedInAsync(cookie)).ShouldBeFalse();
        (await _app.StatusOfAsync(open)).ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Forgetting_on_a_database_from_before_the_emergency_links_still_ends_the_rest()
    {
        await _app.ConnectAsync();
        var cookie = await _app.OpenAsHouseAsync();
        await RenameAsync("emergency_link", "emergency_link_aside");
        try
        {
            await ForgetAsync();
        }
        finally
        {
            await RenameAsync("emergency_link_aside", "emergency_link");
        }

        (await _app.IsSignedInAsync(cookie)).ShouldBeFalse();
    }

    private Task ForgetAsync() => _app.WithAsync(async services =>
        (await services.GetRequiredService<AppLinkPairingService>().ForgetSameServerAsync(CancellationToken.None)).ShouldBeTrue());

    private Task RenameAsync(string from, string to) => _app.WithAsync(services =>
        services.GetRequiredService<SignInLinkedTestDbContext>().Database.ExecuteSqlRawAsync("ALTER TABLE " + from + " RENAME TO " + to));

    [Test]
    public async Task A_clock_turned_back_makes_no_link_and_no_session_valid_again()
    {
        var cookie = await _app.UseAsync(await _app.CreateAsync());
        var open = await _app.CreateAsync();
        _app.Time.Advance(TimeSpan.FromHours(-1));
        (await _app.StatusOfAsync(open)).ShouldBe(HttpStatusCode.Conflict);
        _app.Time.Advance(TimeSpan.FromHours(6));
        await _app.CommandAsync(terminal: true, EmergencyLinkCommand.RevokeAllVerb);

        _app.Time.Advance(TimeSpan.FromHours(-5));

        (await _app.IsSignedInAsync(cookie)).ShouldBeFalse();
        (await _app.StatusOfAsync(open)).ShouldBe(HttpStatusCode.Conflict);
    }

    [TestCase(LlmRoutes.DiscoverProviders)]
    [TestCase(LlmRoutes.Models)]
    [TestCase(LlmRoutes.ModelSync)]
    [TestCase("api/llm/providers/example/models/sync")]
    public async Task The_session_adds_no_AI_models_though_one_after_a_recovery_code_may(string route)
    {
        await _app.ConnectAsync();
        var emergency = await _app.UseAsync(await _app.CreateAsync());
        var recovered = await _app.OpenAsHouseAsync(restricted: true);

        using var refused = await _app.Host.PostAsync("/" + route, new { }, emergency);
        using var other = await _app.Host.PostAsync("/" + route, new { }, recovered);

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        refused.Headers.GetValues(KcRecoveryRestriction.HeaderName).ShouldBe([KcRecoveryRestriction.HeaderValue]);
        other.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Two_uses_at_the_same_time_open_one_session()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var value = await _app.CreateAsync();

            var answers = await Task.WhenAll(Task.Run(() => _app.StatusOfAsync(value)), Task.Run(() => _app.StatusOfAsync(value)));

            answers.Order().ShouldBe([HttpStatusCode.NoContent, HttpStatusCode.Conflict]);
            (await _app.ActiveAsync(OwnerAuthMethod.EmergencyLink)).Count.ShouldBe(1);
        }
    }

    [TestCase("signed out everywhere")]
    [TestCase("revoke-all")]
    [TestCase("signed in at the house")]
    [TestCase("reset")]
    public async Task Whatever_ends_the_link_leaves_no_session_whichever_came_first(string ending)
    {
        await _app.ConnectAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var value = await _app.CreateAsync();

            await Task.WhenAll(Task.Run(() => _app.StatusOfAsync(value)), Task.Run(() => EndAsync(ending)));

            (await _app.ActiveAsync(OwnerAuthMethod.EmergencyLink)).ShouldBeEmpty();
            (await _app.StatusOfAsync(value)).ShouldBe(HttpStatusCode.Conflict);
        }
    }

    private Task EndAsync(string ending) => _app.WithAsync(services => ending switch
    {
        "signed out everywhere" => services.GetRequiredService<ISignInLinkedRepository>().EndOpenedUntilAsync(_app.Now, _app.Now),
        "revoke-all" => services.GetRequiredService<IEmergencyLinkRepository>().RevokeAllAsync(_app.Now),
        "reset" => services.GetRequiredService<IOwnerReset>().ResetAsync(_app.Now),
        _ => _app.OpenAsHouseAsync(),
    });

    [Test]
    public async Task A_sign_out_everywhere_after_the_link_and_before_its_use_ends_the_session_too()
    {
        var value = await _app.CreateAsync();
        _app.Time.Advance(TimeSpan.FromMinutes(1));
        var signedOut = _app.Now;
        _app.Time.Advance(TimeSpan.FromMinutes(1));
        var cookie = await _app.UseAsync(value);

        await _app.WithAsync(services => services.GetRequiredService<ISignInLinkedRepository>().EndOpenedUntilAsync(signedOut, _app.Now));

        (await _app.IsSignedInAsync(cookie)).ShouldBeFalse();
    }

    [Test]
    public async Task A_repeated_sign_out_everywhere_raises_the_owner_number_once()
    {
        await _app.UseAsync(await _app.CreateAsync());
        var signedOut = _app.Now;
        var before = await _app.ReadAsync(context => context.Set<OwnerAccount>().Select(owner => owner.CredentialVersion).SingleAsync());

        for (var answer = 0; answer < 3; answer++)
        {
            await _app.WithAsync(services => services.GetRequiredService<ISignInLinkedRepository>().EndOpenedUntilAsync(signedOut, _app.Now));
        }

        (await _app.ReadAsync(context => context.Set<OwnerAccount>().Select(owner => owner.CredentialVersion).SingleAsync())).ShouldBe(before + 1);
    }

    [Test]
    public async Task A_link_made_after_the_sign_out_everywhere_stays()
    {
        var signedOut = _app.Now;
        _app.Time.Advance(TimeSpan.FromMinutes(1));
        var cookie = await _app.UseAsync(await _app.CreateAsync());
        var open = await _app.CreateAsync();

        await _app.WithAsync(services => services.GetRequiredService<ISignInLinkedRepository>().EndOpenedUntilAsync(signedOut, _app.Now));

        (await _app.IsSignedInAsync(cookie)).ShouldBeTrue();
        (await _app.StatusOfAsync(open)).ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Without_the_mark_the_session_does_not_count()
    {
        var cookie = await _app.UseAsync(await _app.CreateAsync());
        var open = await _app.CreateAsync();

        await _app.ReadAsync(context => context.Set<OwnerAccount>()
            .ExecuteUpdateAsync(set => set.SetProperty(owner => owner.SignInAtHouse, false)));

        (await _app.IsSignedInAsync(cookie)).ShouldBeFalse();
        (await _app.StatusOfAsync(open)).ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task The_session_is_offered_no_proof_at_the_house_and_takes_none()
    {
        var cookie = await _app.UseAsync(await _app.CreateAsync());
        var session = (await _app.ActiveAsync(OwnerAuthMethod.EmergencyLink)).ShouldHaveSingleItem();

        using var start = await _app.Host.PostAsync("/" + SignInRoutes.FreshStart, cookie: cookie);

        start.IsSuccessStatusCode.ShouldBeFalse();
        await _app.WithAsync(async services => (await services.GetRequiredService<ISignInLinkedSessions>()
            .ConfirmAtSourceAsync(session.Id, _app.Now)).ShouldBeFalse());
        (await _app.ActiveAsync(OwnerAuthMethod.EmergencyLink)).ShouldHaveSingleItem().AuthenticatedUtc.ShouldBe(DateTime.UnixEpoch);
        _app.CallsToTheHouse.ShouldBe(0);
    }

    [Test]
    public async Task No_proof_makes_the_session_fresh()
    {
        var cookie = await _app.UseAsync(await _app.CreateAsync());
        var session = (await _app.ActiveAsync(OwnerAuthMethod.EmergencyLink)).ShouldHaveSingleItem();

        using var stepUp = await _app.Host.PostAsync("/" + AuthRoutes.StepUp, new { password = AuthTestHost.Password }, cookie);

        stepUp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        stepUp.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.NotFromHereValue]);
        // The way an app takes after a passkey of its own.
        var renewed = true;
        await _app.WithAsync(async services => renewed = await services.GetRequiredService<IOwnerSessionRepository>()
            .RenewAuthenticationAsync(session.Id, _app.Now));
        renewed.ShouldBeFalse();
        (await _app.ActiveAsync(OwnerAuthMethod.EmergencyLink)).ShouldHaveSingleItem().AuthenticatedUtc.ShouldBe(DateTime.UnixEpoch);
    }

    [Test]
    public async Task The_session_takes_no_place_and_pushes_nobody_out()
    {
        await _app.ConnectAsync();
        for (var place = 0; place < OwnerSessionDefaults.MaxActive; place++)
        {
            _app.Time.Advance(TimeSpan.FromSeconds(1));
            (await _app.OpenAsHouseAsync(restricted: true)).ShouldNotBeNull();
        }

        var cookie = await _app.UseAsync(await _app.CreateAsync());
        (await _app.ActiveAsync(OwnerAuthMethod.Linked)).Count.ShouldBe(OwnerSessionDefaults.MaxActive);

        (await _app.OpenAsHouseAsync(restricted: true)).ShouldNotBeNull();

        (await _app.ActiveAsync(OwnerAuthMethod.Linked)).Count.ShouldBe(OwnerSessionDefaults.MaxActive);
        (await _app.IsSignedInAsync(cookie)).ShouldBeTrue();
    }

    [Test]
    public async Task An_unrestricted_sign_in_ends_the_session_and_the_open_links()
    {
        await _app.ConnectAsync();
        var cookie = await _app.UseAsync(await _app.CreateAsync());
        var open = await _app.CreateAsync();

        var own = await _app.OpenAsHouseAsync();

        (await _app.IsSignedInAsync(own)).ShouldBeTrue();
        (await _app.IsSignedInAsync(cookie)).ShouldBeFalse();
        (await _app.StatusOfAsync(open)).ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task A_noted_revocation_works_first_and_the_new_session_stays()
    {
        await _app.ConnectAsync();
        var own = await _app.OpenAsHouseAsync();
        var value = await _app.CreateAsync();
        await _app.ConnectAsync(AppLinkLinkState.Revoked);

        var cookie = await _app.UseAsync(value);

        (await _app.IsSignedInAsync(cookie)).ShouldBeTrue();
        (await _app.IsSignedInAsync(own)).ShouldBeFalse();
    }

    [Test]
    public async Task The_session_ends_four_hours_after_its_start_though_it_is_used()
    {
        var cookie = await _app.UseAsync(await _app.CreateAsync());
        for (var hour = 0; hour < 3; hour++)
        {
            _app.Time.Advance(TimeSpan.FromHours(1));
            (await _app.IsSignedInAsync(cookie)).ShouldBeTrue();
        }

        _app.Time.Advance(TimeSpan.FromMinutes(59));
        (await _app.IsSignedInAsync(cookie)).ShouldBeTrue();
        _app.Time.Advance(TimeSpan.FromMinutes(1));

        (await _app.IsSignedInAsync(cookie)).ShouldBeFalse();
    }

    [Test]
    public async Task The_session_gives_no_other_app_a_yes_and_is_no_normal_sign_in()
    {
        var before = _app.Now.AddMinutes(-1);
        await _app.UseAsync(await _app.CreateAsync());
        var session = (await _app.ActiveAsync(OwnerAuthMethod.EmergencyLink)).ShouldHaveSingleItem();

        await _app.WithAsync(async services =>
        {
            var source = new KcOwnerSignInSessions<SignInLinkedTestDbContext>(
                services.GetRequiredService<SignInLinkedTestDbContext>(), services.GetRequiredService<IOwnerSessionRepository>(), _app.Time);
            (await source.FindAsync(session.Id.ToString("N"), CancellationToken.None)).ShouldBeNull();
            (await source.SignedInNormallySinceAsync(before, CancellationToken.None)).ShouldBeFalse();
        });
    }

    [Test]
    public async Task The_value_stands_in_no_table_and_no_log()
    {
        var value = await _app.CreateAsync();
        await _app.UseAsync(value);

        foreach (var table in new[] { "emergency_link", "owner_session", "owner_account", "sign_in_event" })
        {
            var rows = await _app.ReadAsync(context => context.Database
                .SqlQueryRaw<string>($"SELECT row_to_json(t)::text AS \"Value\" FROM {table} t").ToListAsync());
            rows.ShouldNotBeEmpty(table);
            rows.ShouldAllBe(row => !row.Contains(value));
        }

        _app.Logs.AllText.ShouldAllBe(line => !line.Contains(value));
    }

    [Test]
    public async Task The_owner_row_stays_exactly_as_it_was()
    {
        var before = await OwnerRowAsync();
        await _app.UseAsync(await _app.CreateAsync());
        await _app.CommandAsync(terminal: true, EmergencyLinkCommand.RevokeAllVerb);

        (await OwnerRowAsync()).ShouldBe(before);
    }

    private Task<string> OwnerRowAsync() =>
        _app.ReadAsync(context => context.Database.SqlQueryRaw<string>("SELECT row_to_json(o)::text AS \"Value\" FROM owner_account o").SingleAsync());

    [Test]
    public async Task The_log_tells_of_the_link_and_of_its_use()
    {
        await _app.UseAsync(await _app.CreateAsync());

        var entries = await _app.ReadAsync(context => context.Set<SignInEvent>().AsNoTracking().OrderBy(entry => entry.Kind).ToListAsync());

        entries.Select(entry => entry.Kind).ShouldBe([SignInEventKind.EmergencyLinkCreated, SignInEventKind.EmergencyLinkUsed]);
        entries.ShouldAllBe(entry => entry.Method == OwnerAuthMethod.EmergencyLink);
        entries[0].Ip.ShouldBeNull();
        entries[1].Ip.ShouldBe(AuthTestHost.DefaultAddress);
        entries[1].SessionId.ShouldBe((await _app.LinksAsync()).Single().SessionId);
    }

    [Test]
    public async Task Only_an_unrestricted_session_confirms_the_notice()
    {
        await _app.ConnectAsync();
        var emergency = await _app.UseAsync(await _app.CreateAsync());
        var id = (await _app.LinksAsync()).Single().Id;
        var seen = "/" + SignInRoutes.OnceNoticeSeen.Replace("{id:guid}", id.ToString());

        using (var refused = await _app.Host.PostAsync(seen, cookie: emergency))
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            refused.Headers.GetValues(KcRecoveryRestriction.HeaderName).ShouldBe([KcRecoveryRestriction.HeaderValue]);
        }

        var own = await _app.OpenAsHouseAsync();
        using var list = await _app.Host.GetAsync("/" + SignInRoutes.OnceNotices, own);
        // The very text the page gets, not a number written anew.
        var text = JsonDocument.Parse(await list.Content.ReadAsStringAsync()).RootElement.EnumerateArray().Single().GetProperty("id").GetString()!;
        Guid.Parse(text).ShouldBe(id);
        using var confirmed = await _app.Host.PostAsync("/" + SignInRoutes.OnceNoticeSeen.Replace("{id:guid}", text), cookie: own);
        confirmed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await NoticesAsync(own)).ShouldBeEmpty();
        using var again = await _app.Host.PostAsync(seen, cookie: own);
        again.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_frame_around_the_app_does_not_confirm_the_notice()
    {
        const string own = "http://localhost";
        const string frame = "http://localhost:5600";
        await _app.DisposeAsync();
        _app = await EmergencyLinkTestApp.StartAsync(frameOrigins: [frame]);
        await _app.ConnectAsync();
        using (var used = await PostFromAsync(own, "/" + SignInRoutes.Once, new { value = await _app.CreateAsync() }))
        {
            used.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var id = (await _app.LinksAsync()).Single().Id;
        var seen = "/" + SignInRoutes.OnceNoticeSeen.Replace("{id:guid}", id.ToString());
        var session = await _app.OpenAsHouseAsync();

        using (var refused = await PostFromAsync(frame, seen, cookie: session))
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            refused.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.OwnPageValue]);
        }

        (await NoticesAsync(session)).ShouldBe([id]);
        using var confirmed = await PostFromAsync(own, seen, cookie: session);
        confirmed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await NoticesAsync(session)).ShouldBeEmpty();
    }

    private Task<HttpResponseMessage> PostFromAsync(string origin, string path, object? body = null, string? cookie = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        request.Headers.Add(HeaderNames.Origin, origin);
        if (cookie is not null)
        {
            request.Headers.Add(HeaderNames.Cookie, cookie);
        }

        return _app.Host.Client.SendAsync(request);
    }

    private async Task<List<Guid>> NoticesAsync(string? cookie)
    {
        using var response = await _app.Host.GetAsync("/" + SignInRoutes.OnceNotices, cookie);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.EnumerateArray()
            .Select(notice => notice.GetProperty("id").GetGuid()).ToList();
    }

    [Test]
    public async Task An_unseen_notice_outlives_the_clearing_and_a_reset()
    {
        await _app.UseAsync(await _app.CreateAsync());
        await _app.WithAsync(services => services.GetRequiredService<IOwnerReset>().ResetAsync(_app.Now));

        await TidyAfterAsync(TimeSpan.FromDays(1000));

        (await _app.LinksAsync()).ShouldHaveSingleItem().SeenUtc.ShouldBeNull();
    }

    [TestCase(false, false, false, 29, 1)]
    [TestCase(false, false, false, 31, 0)]
    [TestCase(true, true, true, 29, 1)]
    [TestCase(true, true, true, 31, 0)]
    [TestCase(true, true, false, 89, 1)]
    [TestCase(true, true, false, 91, 0)]
    [TestCase(true, false, true, 400, 1)]
    public async Task A_row_goes_when_nobody_needs_it_any_more(bool used, bool seen, bool reported, int days, int left)
    {
        var value = await _app.CreateAsync();
        if (used)
        {
            await _app.UseAsync(value);
        }

        DateTime? now = _app.Now;
        await _app.ReadAsync(context => context.Set<EmergencyLink>().ExecuteUpdateAsync(set => set
            .SetProperty(link => link.SeenUtc, seen ? now : null).SetProperty(link => link.ReportedUtc, reported ? now : null)));

        await TidyAfterAsync(TimeSpan.FromDays(days));

        (await _app.LinksAsync()).Count.ShouldBe(left);
    }

    private Task TidyAfterAsync(TimeSpan time) =>
        _app.WithAsync(services => services.GetRequiredService<IEmergencyLinkRepository>().TidyAsync(_app.Now + time + TimeSpan.FromHours(1)));

    [Test]
    public async Task After_ten_minutes_and_after_a_newer_link_the_value_is_worth_nothing()
    {
        var first = await _app.CreateAsync();
        var running = await _app.UseAsync(first);
        var older = await _app.CreateAsync();
        var newer = await _app.CreateAsync();

        (await _app.StatusOfAsync(older)).ShouldBe(HttpStatusCode.Conflict);
        (await _app.IsSignedInAsync(running)).ShouldBeTrue("a link that is only created ends no session");
        _app.Time.Advance(EmergencyLinkRules.LinkLifetime);

        (await _app.StatusOfAsync(newer)).ShouldBe(HttpStatusCode.Conflict);
        (await _app.IsSignedInAsync(running)).ShouldBeTrue();
    }

    [Test]
    public async Task The_use_of_a_newer_link_ends_the_earlier_session()
    {
        var first = await _app.UseAsync(await _app.CreateAsync());

        var second = await _app.UseAsync(await _app.CreateAsync());

        (await _app.IsSignedInAsync(first)).ShouldBeFalse();
        (await _app.IsSignedInAsync(second)).ShouldBeTrue();
    }

    [Test]
    public async Task When_the_session_cannot_be_stored_the_link_is_not_used_up_and_the_earlier_session_stays()
    {
        var running = await _app.UseAsync(await _app.CreateAsync());
        var value = await _app.CreateAsync();
        var hash = (await _app.LinksAsync()).Single(link => link.UsedUtc is null).ValueHash;
        var broken = new OwnerSession
        {
            Id = Guid.NewGuid(), OwnerId = 1, TokenHash = "no hash", AuthMethod = OwnerAuthMethod.EmergencyLink, CreatedUtc = _app.Now,
            IdleExpiresUtc = _app.Now.AddHours(1), AbsoluteExpiresUtc = _app.Now.AddHours(1),
        };

        await Should.ThrowAsync<DbUpdateException>(() => _app.WithAsync(services =>
            services.GetRequiredService<IEmergencyLinkAccountRepository>().UseAsync(hash, broken, atHouseBySetting: false)));

        (await _app.IsSignedInAsync(running)).ShouldBeTrue();
        (await _app.StatusOfAsync(value)).ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_browser_that_is_signed_in_uses_no_link_up()
    {
        await _app.ConnectAsync();
        var value = await _app.CreateAsync();
        var restricted = await _app.OpenAsHouseAsync(restricted: true);

        using (var response = await _app.PresentAsync(value, restricted))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await _app.StatusOfAsync(value)).ShouldBe(HttpStatusCode.NoContent);
        (await _app.ActiveAsync(OwnerAuthMethod.EmergencyLink)).Count.ShouldBe(1);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("short")]
    [TestCase("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task A_wrong_value_gets_the_answer_of_a_used_one(string? value)
    {
        var used = await _app.CreateAsync();
        await _app.UseAsync(used);

        using var wrong = await _app.PresentAsync(value);
        using var again = await _app.PresentAsync(used);

        wrong.StatusCode.ShouldBe(again.StatusCode);
        (await wrong.Content.ReadAsStringAsync()).ShouldBe(await again.Content.ReadAsStringAsync());
        (await _app.ActiveAsync(OwnerAuthMethod.EmergencyLink)).Count.ShouldBe(1);
    }

    [Test]
    public async Task Many_wrong_tries_of_one_address_lock_nobody_else()
    {
        var value = await _app.CreateAsync();
        for (var attempt = 0; attempt < KcAuthFloodGate.PermitsPerWindow; attempt++)
        {
            (await _app.StatusOfAsync("wrong", "203.0.113.77")).ShouldBe(HttpStatusCode.Conflict);
        }

        (await _app.StatusOfAsync(value, "203.0.113.77")).ShouldBe(HttpStatusCode.TooManyRequests);
        using (var start = await _app.Host.PostAsync("/" + SignInRoutes.Start, address: "203.0.113.77"))
        {
            start.StatusCode.ShouldBe(HttpStatusCode.Conflict, "the sign-in at the house counts on its own");
        }

        (await _app.StatusOfAsync(value, "203.0.113.78")).ShouldBe(HttpStatusCode.NoContent);
    }
}
