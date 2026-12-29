// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>The source's side of the proof: what is asked, in which order it is checked, what a yes is worth and when it is over.</summary>
[TestFixture]
[Category("Integration")]
public sealed class SignInFreshSourceTests
{
    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;
    private SignInProofHouse _house = null!;
    private SignInTestLink _link = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _logs = new LogCapture();
        _house = await SignInProofHouse.StartAsync(_time, _logs);
        _link = await SignInTestLink.CreateAsync(_house.Host.App);
    }

    [TearDown]
    public async Task TearDown() => await _house.DisposeAsync();

    [Test]
    public async Task An_announced_request_is_a_question_and_password_and_code_are_the_only_yes()
    {
        var (request, attempt, verifier) = await AnnouncedAsync();

        var question = await _house.AskAsync(request);
        question.Status.ShouldBe(SignInApproveStatuses.Ask);
        question.AppName.ShouldBe("Linked app");
        question.Release.ShouldBeNull();

        using var without = await _house.ApproveFreshAsync(request, null);
        ShouldAsk(without, HttpStatusCode.Forbidden);
        using var wrong = await _house.ApproveFreshAsync(request, _house.NextProof("wrong password here"));
        ShouldAsk(wrong, HttpStatusCode.UnprocessableEntity);
        var yes = await _house.AnswerAsync(request, _house.NextProof());

        yes.Status.ShouldBe(SignInApproveStatuses.Done);
        yes.ReturnAddress.ShouldBe(_link.ReturnOrigin + "/from-house");
        (await CollectAsync(attempt, verifier, yes.Release!)).Kind.ShouldBe(SignInResultKind.Alive);
        (await CollectAsync(attempt, verifier, yes.Release!)).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [Test]
    public async Task A_yes_to_a_linked_app_is_given_with_password_and_code_also_where_a_passkey_is_kept()
    {
        await _house.DisposeAsync();
        await TestDatabase.ResetAsync();
        _house = await SignInProofHouse.StartAsync(_time, _logs, passkeyOrigin: "http://localhost:5210");
        _link = await SignInTestLink.CreateAsync(_house.Host.App);
        await _house.UseAsync(async (context, _) =>
        {
            context.Add(new OwnerPasskey
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, CredentialId = [1], PublicKey = [1], UserHandle = [1], Name = "Laptop",
                CreatedUtc = _time.GetUtcNow().UtcDateTime,
            });
            await context.SaveChangesAsync();
        });
        var (request, _, _) = await AnnouncedAsync();
        var passkey = OwnProofTexts.Scheme + " " + Base64Url.EncodeToString("""{"passkey":{"challengeId":"AQ","credential":{}}}"""u8);

        using var bare = await _house.ApproveFreshAsync(request, null);
        ShouldAsk(bare, HttpStatusCode.Forbidden);
        bare.Headers.Contains(OwnProofTexts.PasskeyHeaderName).ShouldBeFalse();
        using var refused = await _house.ApproveFreshAsync(request, passkey);
        ShouldAsk(refused, HttpStatusCode.Forbidden);
        (await refused.Content.ReadAsStringAsync()).ShouldContain(OwnProofTexts.PasswordAndCodeRequiredTitle);

        (await _house.AnswerAsync(request, _house.NextProof())).Status.ShouldBe(SignInApproveStatuses.Done);
    }

    [Test]
    public async Task One_code_gives_one_yes()
    {
        var first = await AnnouncedAsync();
        var second = await AnnouncedAsync();
        var proof = _house.NextProof();

        (await _house.AnswerAsync(first.Request, proof)).Status.ShouldBe(SignInApproveStatuses.Done);
        using var again = await _house.ApproveFreshAsync(second.Request, proof);

        ShouldAsk(again, HttpStatusCode.UnprocessableEntity);
        (await again.Content.ReadAsStringAsync()).ShouldContain(OwnProofTexts.CodeUsedTitle);
        (await _house.AnswerAsync(second.Request, _house.NextProof())).Status.ShouldBe(SignInApproveStatuses.Done);
    }

    [Test]
    public async Task An_announcement_is_used_up_by_its_yes()
    {
        var (request, _, _) = await AnnouncedAsync();
        await _house.ProvenAsync(request);

        (await _house.AskAsync(request)).Status.ShouldBe(SignInApproveStatuses.Refused);
        (await _house.RefuseAsync(request)).ShouldBeNull();
    }

    [Test]
    public async Task A_request_that_is_refused_anyway_uses_up_no_code()
    {
        var announced = await AnnouncedAsync();
        var invented = Request(Guid.NewGuid(), SignInVerifier.Create());
        var wrongHash = Request(announced.Attempt, SignInVerifier.Create());
        var open = SignInRequest.Create(_link.Id, announced.Attempt, announced.Verifier, SignInKind.Open).Format();
        var confirm = SignInRequest.Create(_link.Id, announced.Attempt, announced.Verifier, SignInKind.Confirm).Format();
        var elsewhere = SignInRequest.Create(Guid.NewGuid(), announced.Attempt, announced.Verifier, SignInKind.Fresh).Format();
        var proof = _house.NextProof();

        foreach (var request in new[] { invented, wrongHash, open, confirm, elsewhere, "x" })
        {
            var answer = await _house.AnswerAsync(request, proof);
            answer.Status.ShouldBe(SignInApproveStatuses.Refused);
            answer.Release.ShouldBeNull();
            answer.ReturnAddress.ShouldBeNull();
        }

        (await _house.AnswerAsync(announced.Request, proof, askingOrigin: "http://127.0.0.1:1")).Reason.ShouldBe(SignInApproveReasons.WrongApp);
        using var noSide = await _house.SendAsync(SignInRoutes.ApproveFresh, new { request = announced.Request }, proof);
        (await noSide.Content.ReadFromJsonAsync<SignInApproveAnswer>())!.Reason.ShouldBe(SignInApproveReasons.UpdateShell);

        (await _house.AnswerAsync(announced.Request, proof, askingOrigin: _link.ReturnOrigin)).Status.ShouldBe(SignInApproveStatuses.Done);
    }

    [Test]
    public async Task An_invented_request_is_no_question_and_refusing_it_counts_for_nothing()
    {
        var announced = await AnnouncedAsync();
        string[] unknown = [Request(Guid.NewGuid(), SignInVerifier.Create()), Request(announced.Attempt, SignInVerifier.Create())];

        foreach (var request in unknown.Concat(unknown))
        {
            var question = await _house.AskAsync(request);
            question.Status.ShouldBe(SignInApproveStatuses.Refused);
            question.AppName.ShouldBeNull();
            (await _house.RefuseAsync(request)).ShouldBeNull();
        }

        (await _house.RefuseAsync(announced.Request, askingOrigin: "http://127.0.0.1:1")).ShouldBeNull();
        (await _house.AskAsync(announced.Request)).Status.ShouldBe(SignInApproveStatuses.Ask);
    }

    [Test]
    public async Task Two_refusals_pause_this_link_only_and_the_code_stays_good()
    {
        var other = await SignInTestLink.CreateAsync(_house.Host.App);
        var third = await AnnouncedAsync();
        foreach (var _ in Enumerable.Range(0, SignInLimits.RefusalsUntilPause))
        {
            (await _house.AskAsync(third.Request)).Status.ShouldBe(SignInApproveStatuses.Ask);
            (await _house.RefuseAsync((await AnnouncedAsync()).Request)).ShouldBe(_link.ReturnOrigin + "/from-house");
        }

        var elsewhere = await AnnouncedAsync(other);
        var proof = _house.NextProof();
        var paused = await _house.AnswerAsync(third.Request, proof);

        paused.Status.ShouldBe(SignInApproveStatuses.Paused);
        paused.Release.ShouldBeNull();
        (await _house.AskAsync(third.Request)).Status.ShouldBe(SignInApproveStatuses.Paused);
        (await _house.AnswerAsync(elsewhere.Request, proof)).Status.ShouldBe(SignInApproveStatuses.Done);

        _time.Advance(SignInLimits.RefusalPause);
        (await _house.AnswerAsync((await AnnouncedAsync()).Request, _house.NextProof())).Status.ShouldBe(SignInApproveStatuses.Done);
    }

    [Test]
    public async Task Refusals_far_apart_pause_nothing_and_one_request_counts_once()
    {
        var first = await AnnouncedAsync();
        (await _house.RefuseAsync(first.Request)).ShouldNotBeNull();
        (await _house.RefuseAsync(first.Request)).ShouldBeNull();
        (await _house.AskAsync((await AnnouncedAsync()).Request)).Status.ShouldBe(SignInApproveStatuses.Ask);
        _time.Advance(SignInLimits.RefusalWindow);
        await _house.RefuseAsync((await AnnouncedAsync()).Request);

        (await _house.AskAsync((await AnnouncedAsync()).Request)).Status.ShouldBe(SignInApproveStatuses.Ask);
    }

    [Test]
    public async Task An_emergency_session_may_look_and_refuse_but_never_prove()
    {
        var (request, _, _) = await AnnouncedAsync();
        await _house.RestrictSessionsAsync();

        (await _house.AskAsync(request)).Status.ShouldBe(SignInApproveStatuses.Ask);
        using var proven = await _house.ApproveFreshAsync(request, _house.NextProof());
        proven.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        proven.Headers.Contains(KcRecoveryRestriction.HeaderName).ShouldBeTrue();
        (await ApprovalsAsync()).ShouldBe(0);

        (await _house.RefuseAsync(request)).ShouldBe(_link.ReturnOrigin + "/from-house");
    }

    [Test]
    public async Task A_session_of_an_emergency_link_never_proves_with_the_right_password_and_code()
    {
        var (request, _, _) = await AnnouncedAsync();
        await _house.RestrictSessionsAsync();
        await _house.UseAsync((context, _) => context.Set<OwnerSession>()
            .ExecuteUpdateAsync(set => set.SetProperty(session => session.AuthMethod, OwnerAuthMethod.EmergencyLink)));

        foreach (var atHouse in new[] { false, true })
        {
            await _house.UseAsync((context, _) => context.Set<OwnerAccount>()
                .ExecuteUpdateAsync(set => set.SetProperty(owner => owner.SignInAtHouse, atHouse)));
            using var proven = await _house.ApproveFreshAsync(request, _house.NextProof());
            proven.StatusCode.ShouldBe(atHouse ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized);
        }

        (await ApprovalsAsync()).ShouldBe(0);
    }

    [TestCase(SignInRoutes.ApproveFresh)]
    [TestCase(SignInRoutes.Refuse)]
    public async Task Both_answers_need_the_owners_session_the_write_guard_and_leave_nothing_in_a_cache(string route)
    {
        var (request, _, _) = await AnnouncedAsync();
        var body = new { request, way = "browser" };

        using var signedOut = await _house.SendAsync(route, body, _house.NextProof(), signedIn: false);
        using var unguarded = await _house.SendAsync(route, body, _house.NextProof(), change: message => message.Headers.Add(SignInProofHouse.NoGuardHeader, "1"));
        using var foreign = await _house.SendAsync(route, body, _house.NextProof(), change: message =>
        {
            message.Headers.Remove("Sec-Fetch-Site");
            message.Headers.Add("Sec-Fetch-Site", "same-site");
        });
        using var answered = await _house.SendAsync(route, body, _house.NextProof());

        signedOut.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unguarded.StatusCode.ShouldBe((HttpStatusCode)418);
        foreign.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        answered.StatusCode.ShouldBe(HttpStatusCode.OK);
        answered.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Test]
    public async Task A_yes_is_for_its_kind_only()
    {
        var proof = await AnnouncedAsync();
        var proven = await _house.ProvenAsync(proof.Request);
        var verifier = SignInVerifier.Create();
        var attempt = Guid.NewGuid();
        var open = await _house.AskAsync(SignInRequest.Create(_link.Id, attempt, verifier, SignInKind.Open).Format());

        (await _link.CollectAsync(proof.Attempt, proof.Verifier, proven)).Kind.ShouldBe(SignInResultKind.Ended);
        (await CollectAsync(attempt, verifier, open.Release!)).Kind.ShouldBe(SignInResultKind.Ended);
        // Asking with the wrong kind used neither of them up.
        (await CollectAsync(proof.Attempt, proof.Verifier, proven)).Kind.ShouldBe(SignInResultKind.Alive);
        (await _link.CollectAsync(attempt, verifier, open.Release!)).Kind.ShouldBe(SignInResultKind.Alive);
    }

    [Test]
    public async Task A_collected_proof_is_over_and_reaches_no_session_of_the_house()
    {
        var (request, attempt, verifier) = await AnnouncedAsync();
        var reference = (await CollectAsync(attempt, verifier, await _house.ProvenAsync(request))).SessionReference!;

        (await _link.StatusAsync(attempt, reference, used: true, kind: SignInKind.Fresh)).Kind.ShouldBe(SignInResultKind.Ended);
        (await _link.SignOffAsync(attempt, reference, SignInKind.Fresh)).Kind.ShouldBe(SignInResultKind.Ended);

        using var house = await _house.Host.GetAsync("/api/session/events/reset", _house.Cookie);
        house.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Signing_out_everywhere_ends_a_proof_that_was_not_collected()
    {
        var (request, attempt, verifier) = await AnnouncedAsync();
        var release = await _house.ProvenAsync(request);
        await _house.SignOutEverywhereAsync();

        (await CollectAsync(attempt, verifier, release)).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [Test]
    public async Task Taking_the_right_or_the_link_away_ends_question_and_proof()
    {
        var proven = await AnnouncedAsync();
        var release = await _house.ProvenAsync(proven.Request);
        var waiting = await AnnouncedAsync();
        await _house.UseAsync((context, _) => context.Set<AppLinkClient>()
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AllowedSections, "ai-providers")));

        (await _house.AskAsync(waiting.Request)).Status.ShouldBe(SignInApproveStatuses.Refused);
        (await _house.AnswerAsync(waiting.Request, _house.NextProof())).Status.ShouldBe(SignInApproveStatuses.Refused);
        (await CollectAsync(proven.Attempt, proven.Verifier, release)).Kind.ShouldBe(SignInResultKind.Ended);

        await _house.UseAsync((context, _) => context.Set<AppLinkClient>().ExecuteUpdateAsync(set => set
            .SetProperty(row => row.AllowedSections, "ai-providers,sign-in").SetProperty(row => row.State, AppLinkClientState.Revoked)));
        (await _house.AnswerAsync(waiting.Request, _house.NextProof())).Status.ShouldBe(SignInApproveStatuses.Refused);
    }

    [Test]
    public async Task An_announcement_lives_five_minutes()
    {
        var (request, _, _) = await AnnouncedAsync();
        _time.Advance(SignInLimits.AttemptLifetime - TimeSpan.FromSeconds(1));
        (await _house.AskAsync(request)).Status.ShouldBe(SignInApproveStatuses.Ask);
        _time.Advance(TimeSpan.FromSeconds(1));

        (await _house.AskAsync(request)).Status.ShouldBe(SignInApproveStatuses.Refused);
    }

    [Test]
    public async Task A_link_has_three_announcements_and_takes_no_place_of_another()
    {
        var other = await SignInTestLink.CreateAsync(_house.Host.App);
        var elsewhere = await AnnouncedAsync(other);
        var own = new List<string>();
        for (var index = 0; index <= SignInLimits.MaxAnnouncementsPerLink; index++)
        {
            own.Add((await AnnouncedAsync()).Request);
        }

        (await _house.AskAsync(own[0])).Status.ShouldBe(SignInApproveStatuses.Refused);
        foreach (var request in own.Skip(1).Append(elsewhere.Request))
        {
            (await _house.AskAsync(request)).Status.ShouldBe(SignInApproveStatuses.Ask);
        }
    }

    [Test]
    public async Task An_announcement_names_a_proof_an_attempt_and_a_hash()
    {
        var hash = SignInVerifier.Create().Hash();
        object[] bodies =
        [
            new { attemptId = Guid.NewGuid(), kind = "open", verifierHash = hash },
            new { attemptId = Guid.Empty, kind = "fresh", verifierHash = hash },
            new { attemptId = Guid.NewGuid(), kind = "fresh", verifierHash = hash.ToUpperInvariant() },
            new { attemptId = Guid.NewGuid(), kind = "fresh", verifierHash = hash[1..] },
            new { attemptId = Guid.NewGuid(), kind = "fresh", verifierHash = hash, sessionReference = SignInSessionReference.Create() },
        ];

        foreach (var body in bodies)
        {
            using var response = await _link.PostAsync(SignInRoutes.Status, body, SignInTestLink.Number());
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        (await _link.StatusAsync(Guid.NewGuid(), kind: SignInKind.Fresh)).Kind.ShouldBe(SignInResultKind.Ended);
    }

    [Test]
    public async Task With_the_option_off_the_house_says_no_and_maps_nothing()
    {
        await _house.DisposeAsync();
        await TestDatabase.ResetAsync();
        _house = await SignInProofHouse.StartAsync(_time, _logs, offered: false);
        _link = await SignInTestLink.CreateAsync(_house.Host.App);
        var attempt = Guid.NewGuid();
        var verifier = SignInVerifier.Create();

        (await _link.StatusAsync(attempt, kind: SignInKind.Fresh, verifierHash: verifier.Hash())).Kind.ShouldBe(SignInResultKind.Ended);
        (await _house.AskAsync(Request(attempt, verifier))).Status.ShouldBe(SignInApproveStatuses.Refused);
        Should.Throw<InvalidOperationException>(
            () => ((IEndpointRouteBuilder)_house.Host.App).MapCogiArtCommonSignInFresh(KcAuthOptions.DefaultSchemeName, (_, _) => { }));
    }

    [Test]
    public void The_answers_are_pinned_to_the_scheme_the_proof_is_checked_against() =>
        Should.Throw<InvalidOperationException>(
            () => ((IEndpointRouteBuilder)_house.Host.App).MapCogiArtCommonSignInFresh("another-scheme", (_, _) => { }));

    [Test]
    public async Task No_secret_reaches_a_log_line()
    {
        var (request, _, verifier) = await AnnouncedAsync();
        var proof = _house.NextProof();
        var release = (await _house.AnswerAsync(request, proof)).Release!;

        SecretLeakScan.FindLeak(
            [], [("verifier", verifier.Format()), ("release value", release), ("request", request), ("proof", proof)], [], _logs.Entries)
            .ShouldBeNull();
    }

    private static void ShouldAsk(HttpResponseMessage answer, HttpStatusCode status)
    {
        answer.StatusCode.ShouldBe(status);
        answer.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([OwnProofTexts.HeaderValue]);
    }

    private string Request(Guid attempt, SignInVerifier verifier) =>
        SignInRequest.Create(_link.Id, attempt, verifier, SignInKind.Fresh).Format();

    private Task<SignInResult> CollectAsync(Guid attempt, SignInVerifier verifier, string release) =>
        _link.CollectAsync(attempt, verifier, release, kind: SignInKind.Fresh);

    private async Task<(string Request, Guid Attempt, SignInVerifier Verifier)> AnnouncedAsync(SignInTestLink? link = null)
    {
        link ??= _link;
        var attempt = Guid.NewGuid();
        var verifier = SignInVerifier.Create();
        (await link.StatusAsync(attempt, kind: SignInKind.Fresh, verifierHash: verifier.Hash())).Kind.ShouldBe(SignInResultKind.Alive);
        return (SignInRequest.Create(link.Id, attempt, verifier, SignInKind.Fresh).Format(), attempt, verifier);
    }

    private async Task<int> ApprovalsAsync()
    {
        var count = 0;
        await _house.UseAsync(async (context, _) => count = await context.Set<SignInApproval>().CountAsync());
        return count;
    }
}
