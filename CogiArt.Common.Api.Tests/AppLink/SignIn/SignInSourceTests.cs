// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;
using System.Security.Cryptography;
using Shouldly;
using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

[TestFixture]
[Category("Integration")]
public sealed class SignInSourceTests
{
    private const string Session = "session-1";
    private const string OtherSession = "session-2";

    private ManualTimeProvider _time = null!;
    private FakeSignInSessions _sessions = null!;
    private LogCapture _logs = null!;
    private WebApplication _source = null!;
    private SignInTestLink _link = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _sessions = new FakeSignInSessions();
        Alive(Session);
        _logs = new LogCapture();
        _source = await StartAsync();
        _link = await SignInTestLink.CreateAsync(_source);
    }

    [TearDown]
    public async Task TearDown() => await _source.DisposeAsync();

    [Test]
    public async Task A_yes_is_collected_once_and_names_the_session_by_a_reference_only()
    {
        var (attempt, verifier, release) = await ApprovedAsync();

        var first = await _link.CollectAsync(attempt, verifier, release);
        var second = await _link.CollectAsync(attempt, verifier, release);

        first.Kind.ShouldBe(SignInResultKind.Alive);
        first.Remaining!.Value.ShouldBeInRange(TimeSpan.FromHours(9), TimeSpan.FromHours(10));
        SignInSessionReference.IsValid(first.SessionReference).ShouldBeTrue();
        second.Kind.ShouldBe(SignInResultKind.Ended);
    }

    [Test]
    public async Task Without_a_session_the_page_hears_signed_out()
    {
        var answer = await ApproveAsync(Request(out _, out _), session: null);

        answer.Status.ShouldBe(SignInApproveStatuses.SignedOut);
        answer.Release.ShouldBeNull();
    }

    [Test]
    public async Task A_collect_with_a_member_the_source_does_not_know_is_answered()
    {
        // A newer app sends members an older source does not know, such as acceptsRestricted.
        var request = Request(out var attempt, out var verifier);
        var approved = await ApproveAsync(request);
        var number = RandomNumberGenerator.GetBytes(AppLinkProtocol.RequestNumberBytes);
        var body = new
        {
            attemptId = attempt, kind = SignInKinds.Text(SignInKind.Open), verifier = verifier.Format(), releaseValue = approved.Release,
            somethingNewer = true,
        };

        using var response = await _link.PostAsync(SignInRoutes.Collect, body, number);

        (await _link.ReadAsync(response, SignInAnswerPurpose.Approval, attempt, null, number)).Kind.ShouldBe(SignInResultKind.Alive);
    }

    [Test]
    public async Task A_restricted_session_gives_an_app_that_cannot_hold_it_no_yes()
    {
        _sessions.Living[Session] = _sessions.Living[Session] with { Restricted = true, StartedUtc = _time.GetUtcNow().UtcDateTime };
        var request = Request(out var attempt, out var verifier);
        var approved = await ApproveAsync(request);

        (await _link.CollectAsync(attempt, verifier, approved.Release!)).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [TestCase("ai-providers", AppLinkClientState.Active)]
    [TestCase("sign-in", AppLinkClientState.Revoked)]
    public async Task A_link_without_the_right_or_revoked_gets_no_yes(string sections, AppLinkClientState state)
    {
        _link = await SignInTestLink.CreateAsync(_source, sections, state);

        (await ApproveAsync(Request(out _, out _))).Status.ShouldBe(SignInApproveStatuses.Refused);
    }

    [Test]
    public async Task Confirm_requests_foreign_text_and_a_repeated_attempt_are_refused()
    {
        var confirm = SignInRequest.Create(_link.Id, Guid.NewGuid(), SignInVerifier.Create(), SignInKind.Confirm).Format();
        var repeated = Request(out _, out _);

        (await ApproveAsync(confirm)).Status.ShouldBe(SignInApproveStatuses.Refused);
        (await ApproveAsync("cogiart-signin1.nonsense")).Status.ShouldBe(SignInApproveStatuses.Refused);
        (await ApproveAsync(repeated)).Status.ShouldBe(SignInApproveStatuses.Done);
        (await ApproveAsync(repeated)).Status.ShouldBe(SignInApproveStatuses.Refused);
    }

    [Test]
    public async Task A_wrong_verifier_or_release_value_gets_no_yes_and_does_not_use_it_up()
    {
        var (attempt, verifier, release) = await ApprovedAsync();

        (await _link.CollectAsync(attempt, SignInVerifier.Create(), release)).Kind.ShouldBe(SignInResultKind.Ended);
        (await _link.CollectAsync(attempt, verifier, SignInReleaseValue.Create().Format())).Kind.ShouldBe(SignInResultKind.Ended);
        (await _link.CollectAsync(attempt, verifier, release)).Kind.ShouldBe(SignInResultKind.Alive);
    }

    [Test]
    public async Task A_yes_is_void_after_sixty_seconds()
    {
        var (attempt, verifier, release) = await ApprovedAsync();
        _time.Advance(SignInLimits.ApprovalLifetime);

        (await _link.CollectAsync(attempt, verifier, release)).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Signing_out_or_restricting_between_yes_and_collection_gives_no_yes(bool signedOut)
    {
        var (attempt, verifier, release) = await ApprovedAsync();
        if (signedOut)
        {
            _sessions.Living.Remove(Session);
        }
        else
        {
            _sessions.Living[Session] = _sessions.Living[Session] with { Restricted = true, StartedUtc = _time.GetUtcNow().UtcDateTime };
        }

        (await _link.CollectAsync(attempt, verifier, release)).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [Test]
    public async Task Taking_the_right_away_is_answered_sealed_as_ended_and_never_403()
    {
        var (attempt, reference) = await CollectedAsync();
        await SetSectionsAsync("ai-providers");

        (await _link.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);
        (await _link.StatusAsync(Guid.NewGuid())).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [Test]
    public async Task Status_counts_as_a_use_only_when_the_app_says_it_was_used()
    {
        var (attempt, reference) = await CollectedAsync();

        (await _link.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Alive);
        _sessions.Used.ShouldBeEmpty();
        (await _link.StatusAsync(attempt, reference, used: true)).Kind.ShouldBe(SignInResultKind.Alive);
        _sessions.Used.ShouldBe([Session]);
    }

    [Test]
    public async Task An_ended_session_or_a_foreign_reference_is_ended()
    {
        var (attempt, reference) = await CollectedAsync();

        (await _link.StatusAsync(attempt, SignInSessionReference.Create())).Kind.ShouldBe(SignInResultKind.Ended);
        (await _link.StatusAsync(Guid.NewGuid(), reference)).Kind.ShouldBe(SignInResultKind.Ended);
        var other = await SignInTestLink.CreateAsync(_source);
        (await other.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);
        _sessions.Living.Remove(Session);
        (await _link.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [Test]
    public async Task Status_without_a_reference_only_asks_about_the_right_and_reports_the_last_sign_out_everywhere()
    {
        var before = await _link.StatusAsync(Guid.NewGuid());
        _sessions.SignedOutEverywhereUtc = _time.GetUtcNow().UtcDateTime;
        _time.Advance(TimeSpan.FromSeconds(90));
        var after = await _link.StatusAsync(Guid.NewGuid());

        before.Kind.ShouldBe(SignInResultKind.Alive);
        before.SinceSignOutEverywhere.ShouldBeNull();
        after.Kind.ShouldBe(SignInResultKind.Alive);
        after.SinceSignOutEverywhere.ShouldBe(TimeSpan.FromSeconds(90));
    }

    [Test]
    public async Task A_sign_out_mark_from_the_future_is_moved_to_now_once()
    {
        _sessions.SignedOutEverywhereUtc = _time.GetUtcNow().UtcDateTime.AddHours(5);

        (await _link.StatusAsync(Guid.NewGuid())).SinceSignOutEverywhere.ShouldBe(TimeSpan.Zero);
        _time.Advance(TimeSpan.FromSeconds(90));
        (await _link.StatusAsync(Guid.NewGuid())).SinceSignOutEverywhere.ShouldBe(TimeSpan.FromSeconds(90));
    }

    [Test]
    public async Task A_revoked_link_hears_revoked_on_all_three_routes()
    {
        var (attempt, reference) = await CollectedAsync();
        await using (var context = NewContext())
        {
            await context.Set<AppLinkClient>().ExecuteUpdateAsync(set => set.SetProperty(row => row.State, AppLinkClientState.Revoked));
        }

        (await _link.CollectAsync(attempt, SignInVerifier.Create(), SignInReleaseValue.Create().Format())).Kind
            .ShouldBe(SignInResultKind.Revoked);
        (await _link.StatusAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Revoked);
        (await _link.SignOffAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Revoked);
        _sessions.Ended.ShouldBeEmpty();
    }

    [Test]
    public async Task Sign_off_ends_exactly_that_session_even_without_the_right()
    {
        Alive(OtherSession);
        var (attempt, reference) = await CollectedAsync();
        await SetSectionsAsync(string.Empty);
        var other = await SignInTestLink.CreateAsync(_source);

        (await other.SignOffAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);
        (await _link.SignOffAsync(attempt, SignInSessionReference.Create())).Kind.ShouldBe(SignInResultKind.Ended);
        _sessions.Ended.ShouldBeEmpty();
        (await _link.SignOffAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);
        (await _link.SignOffAsync(attempt, reference)).Kind.ShouldBe(SignInResultKind.Ended);

        _sessions.Ended.ShouldBe([Session]);
        _sessions.Living.Keys.ShouldBe([OtherSession]);
    }

    [Test]
    public async Task Link_routes_need_the_link_token_and_a_request_number()
    {
        var body = new SignInStatusRequest { AttemptId = Guid.NewGuid(), Kind = SignInKinds.Text(SignInKind.Open) };
        var client = _source.GetTestClient();
        using var anonymous = await client.PostAsJsonAsync(SignInRoutes.Status, body);
        using var wrongToken = await _link.PostAsync(SignInRoutes.Status, body, SignInTestLink.Number(), _link.Token + "x");
        using var shortNumber = await _link.PostAsync(SignInRoutes.Status, body, new byte[16]);
        using var browser = new HttpRequestMessage(HttpMethod.Post, SignInRoutes.Status);
        browser.Headers.Add(HeaderNames.Origin, "http://127.0.0.1:1");
        browser.Headers.Add(HeaderNames.Authorization, "Bearer " + _link.Token);
        using var fromPage = await client.SendAsync(browser);

        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        wrongToken.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        shortNumber.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        fromPage.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_link_token_does_not_stand_for_the_owner_on_approve()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SignInRoutes.Approve)
        {
            Content = JsonContent.Create(new { request = Request(out _, out _) }),
        };
        request.Headers.Add(HeaderNames.Authorization, "Bearer " + _link.Token);
        using var response = await _source.GetTestClient().SendAsync(request);

        (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!.Status.ShouldBe(SignInApproveStatuses.SignedOut);
    }

    [Test]
    public async Task No_secret_of_a_sign_in_reaches_a_log_line()
    {
        var request = Request(out var attempt, out var verifier);
        var approved = await ApproveAsync(request);
        var collected = await _link.CollectAsync(attempt, verifier, approved.Release!);
        await _link.SignOffAsync(attempt, collected.SessionReference!);

        SecretLeakScan.FindLeak(
            [],
            [
                ("request", request), ("verifier", verifier.Format()), ("release value", approved.Release!),
                ("session reference", collected.SessionReference!), ("link token", _link.Token),
            ],
            [], _logs.Entries).ShouldBeNull();
    }

    private void Alive(string id) =>
        _sessions.Living[id] = new SignInSourceSession(id, false, _time.GetUtcNow().UtcDateTime.AddHours(10));

    private Task<WebApplication> StartAsync() =>
        AppLinkSourceHost.StartAsync(
            new FakeSharedProviders(), _logs, _time,
            services: services =>
            {
                services.AddDbContext<SignInSourceTestDbContext>(options =>
                    options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
                services.AddSingleton<ISignInSourceSessions>(_sessions);
                services.AddScoped(provider =>
                    new SignInSourceTestDbContextAccessor(provider.GetRequiredService<SignInSourceTestDbContext>()));
                services.AddCogiArtCommonSignInSource<SignInSourceTestDbContext>();
            },
            map: app => app.MapCogiArtCommonSignInSource((_, _) => { }));

    private SignInSourceTestDbContext NewContext() => new(
        new DbContextOptionsBuilder<SignInSourceTestDbContext>()
            .UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

    private async Task SetSectionsAsync(string sections)
    {
        await using var context = NewContext();
        await context.Set<AppLinkClient>().Where(row => row.Id == _link.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AllowedSections, sections));
    }

    private string Request(out Guid attempt, out SignInVerifier verifier)
    {
        attempt = Guid.NewGuid();
        verifier = SignInVerifier.Create();
        return SignInRequest.Create(_link.Id, attempt, verifier, SignInKind.Open).Format();
    }

    private async Task<SignInApproveAnswer> ApproveAsync(string requestText, string? session = Session)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SignInRoutes.Approve)
        {
            Content = JsonContent.Create(new { request = requestText }),
        };
        if (session is not null)
        {
            request.Headers.Add(FakeSignInSessions.Header, session);
        }

        using var response = await _source.GetTestClient().SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<SignInApproveAnswer>())!;
    }

    private async Task<(Guid Attempt, SignInVerifier Verifier, string Release)> ApprovedAsync()
    {
        var request = Request(out var attempt, out var verifier);
        var answer = await ApproveAsync(request);
        answer.Status.ShouldBe(SignInApproveStatuses.Done);
        return (attempt, verifier, answer.Release!);
    }

    private async Task<(Guid Attempt, string Reference)> CollectedAsync()
    {
        var (attempt, verifier, release) = await ApprovedAsync();
        var result = await _link.CollectAsync(attempt, verifier, release);
        result.Kind.ShouldBe(SignInResultKind.Alive);
        return (attempt, result.SessionReference!);
    }
}
