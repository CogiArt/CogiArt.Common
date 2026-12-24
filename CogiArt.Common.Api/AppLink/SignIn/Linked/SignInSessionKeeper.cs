// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Keeps this app's sessions in step with the source, on real requests only: a derived session ends with the source's session, the
/// right, the link or 48 hours without a confirmation; a revoked link or "signed out everywhere" at the source ends the owner's own
/// sessions too. It also takes a sign-out to the source and repeats it until confirmed.
/// </summary>
/// <param name="links">The link row</param>
/// <param name="rows">The sign-in rows</param>
/// <param name="source">The source's sign-in routes</param>
/// <param name="sessions">The sessions the sign-in works on</param>
/// <param name="attempts">The open attempts</param>
/// <param name="uses">The sessions used since the last question</param>
/// <param name="protector">Protects the session reference</param>
/// <param name="options">The hosting mode, for the attempt cookies</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives session ids, never a reference</param>
public sealed class SignInSessionKeeper(
    SignInLinkReader links,
    ISignInLinkedRepository rows,
    SignInSourceClient source,
    ISignInLinkedSessions sessions,
    SignInAttemptStore attempts,
    SignInUseStore uses,
    AppLinkSecretProtector protector,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time,
    ILogger<SignInSessionKeeper> logger) : IOwnerSessionGate, IHouseSessionCheck
{
    private static readonly TimeSpan SignOffRetention = TimeSpan.FromDays(OwnerSessionDefaults.AbsoluteDays);

    public Task<bool> HoldsAsync(HttpContext context, ValidatedOwnerSession session, CancellationToken cancellationToken) =>
        HoldsAsync(context, session.Id, session.AuthMethod == OwnerAuthMethod.Linked, cancellationToken);

    /// <param name="context">The request that presented the session</param>
    /// <param name="sessionId">The session</param>
    /// <param name="isDerived">True when the session says it was opened by the shared sign-in</param>
    /// <param name="cancellationToken">Cancels the work</param>
    /// <returns>False when the session must end</returns>
    public async Task<bool> HoldsAsync(HttpContext context, Guid sessionId, bool isDerived, CancellationToken cancellationToken)
    {
        var link = await links.ReadAsync(cancellationToken);
        if (await ApplyRevocationAsync(link, cancellationToken))
        {
            // What the revocation ends is decided by the sessions: an app's own session stays.
            return await sessions.IsActiveAsync(sessionId);
        }

        if (await sessions.EmergencyHoldsAsync(sessionId, cancellationToken) is { } emergency)
        {
            if (!emergency)
            {
                return false;
            }

            isDerived = false;
        }

        var row = await rows.FindSessionAsync(sessionId, cancellationToken);
        var now = Now();
        if (row is null ? isDerived : !Holds(row, link, now))
        {
            await sessions.RevokeAsync(sessionId);
            return false;
        }

        if (row is not null && !KcBackgroundRequest.IsMarked(context))
        {
            uses.Mark(sessionId);
        }

        if (await UsableAsync(link, cancellationToken) is not { } active || !await ClaimAsync(row, now))
        {
            return true;
        }

        var reference = row is null ? null : Reference(row.ProtectedReference);
        if (row is not null && reference is null)
        {
            await sessions.RevokeAsync(sessionId);
            return false;
        }

        await AskAsync(
            active,
            row,
            new SignInStatusRequest
            {
                AttemptId = row?.AttemptId ?? Guid.NewGuid(), Kind = SignInKinds.Text(row?.Kind ?? SignInKind.Open),
                SessionReference = reference, Used = row is not null && uses.Take(sessionId),
            },
            row?.Kind ?? SignInKind.Open);
        return await sessions.IsActiveAsync(sessionId);
    }

    /// <summary>Asks the source about a derived session now, whenever it was asked last. For the moment before a sensitive step.</summary>
    /// <param name="sessionId">The session; one the source did not open counts as ended</param>
    /// <param name="cancellationToken">Cancels the work</param>
    public async Task<HouseSessionState> AskNowAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        if (await rows.FindSessionAsync(sessionId, cancellationToken) is not { } row || Reference(row.ProtectedReference) is not { } reference
            || await UsableAsync(await links.ReadAsync(cancellationToken), cancellationToken) is not { } link || link.LinkId != row.LinkId)
        {
            return HouseSessionState.Ended;
        }

        var call = await AskAsync(
            link,
            row,
            new SignInStatusRequest { AttemptId = row.AttemptId, Kind = SignInKinds.Text(row.Kind), SessionReference = reference },
            row.Kind);
        if (!await sessions.IsActiveAsync(sessionId))
        {
            return HouseSessionState.Ended;
        }

        return call is { TokenRefused: false, Result.Kind: SignInResultKind.Alive } ? HouseSessionState.Holds : HouseSessionState.Unreachable;
    }

    /// <summary>
    /// Ends what a sign-out of this browser must end besides its own session: all open attempts, and the sessions already opened from
    /// attempts this browser still holds a cookie of (their finish answer has not arrived, so it does not know them yet).
    /// </summary>
    public Task SigningOutAsync(HttpContext context, ValidatedOwnerSession? session, CancellationToken cancellationToken) =>
        SigningOutAsync(context, session?.Id);

    /// <param name="context">The request that signs out; its attempt cookies are read</param>
    /// <param name="sessionId">The session that signs out; null when none is left</param>
    public async Task SigningOutAsync(HttpContext context, Guid? sessionId)
    {
        var mode = options.Value.Hosting.Mode;
        var linkId = (await links.ReadAsync(CancellationToken.None))?.LinkId ?? Guid.Empty;
        var queued = false;
        using (await attempts.EnterAsync(CancellationToken.None))
        {
            attempts.Clear();
            if (sessionId is { } signingOut && await rows.FindSessionAsync(signingOut, CancellationToken.None) is { } own)
            {
                await QueueSignOffAsync(own);
                queued = true;
            }

            foreach (var (attemptId, verifier) in SignInAttemptCookie.Held(context, mode, linkId))
            {
                if (await rows.FindSessionByAttemptAsync(attemptId, CancellationToken.None) is { } opened
                    && opened.SessionId != sessionId && SignInVerifier.Parse(verifier)?.Matches(opened.VerifierHash) == true)
                {
                    await QueueSignOffAsync(opened);
                    await sessions.RevokeAsync(opened.SessionId);
                    queued = true;
                }

                SignInAttemptCookie.Delete(context, mode, linkId, attemptId);
            }
        }

        if (queued)
        {
            await DeliverSignOffsAsync(CancellationToken.None);
        }
    }

    private Task QueueSignOffAsync(SignInDerivedSession row) =>
        rows.AddSignOffAsync(new SignInPendingSignOff
        {
            Id = Guid.NewGuid(), LinkId = row.LinkId, AttemptId = row.AttemptId, Kind = row.Kind,
            ProtectedReference = row.ProtectedReference, CreatedUtc = Now(),
        });

    /// <summary>Sends every unconfirmed sign-out again; drops those of a gone link and those older than any session.</summary>
    /// <returns>True when nothing is left to confirm</returns>
    public async Task<bool> DeliverSignOffsAsync(CancellationToken cancellationToken)
    {
        var pending = await rows.ListSignOffsAsync(cancellationToken);
        if (pending.Count == 0)
        {
            return true;
        }

        var link = await UsableAsync(await links.ReadAsync(cancellationToken), cancellationToken);
        var left = false;
        foreach (var signOff in pending)
        {
            var reference = Reference(signOff.ProtectedReference);
            if (link?.LinkId == signOff.LinkId && reference is not null
                && Now() - signOff.CreatedUtc < SignOffRetention)
            {
                var call = await source.SignOffAsync(
                    link,
                    new SignInSignOffRequest
                    {
                        AttemptId = signOff.AttemptId, Kind = SignInKinds.Text(signOff.Kind), SessionReference = reference,
                    },
                    signOff.Kind);
                if (!call.TokenRefused && call.Result.Kind is not (SignInResultKind.Ended or SignInResultKind.Revoked))
                {
                    left = true;
                    continue;
                }
            }

            await rows.RemoveSignOffAsync(signOff.Id);
        }

        return !left;
    }

    /// <summary>The link to ask; null without one and once its revocation was applied, also while the row does not say so yet.</summary>
    public async Task<SignInActiveLink?> UsableAsync(AppLinkSource? link, CancellationToken cancellationToken) =>
        links.Open(link) is { } open && (await rows.ReadMarkAsync(cancellationToken))?.RevokedLinkId != open.LinkId ? open : null;

    /// <summary>The source ended this link: the row says so, or its revocation was applied here already.</summary>
    public async Task<bool> HasEndedAsync(AppLinkSource? link, CancellationToken cancellationToken) =>
        link is not null
        && (link.State == AppLinkLinkState.Revoked || (await rows.ReadMarkAsync(cancellationToken))?.RevokedLinkId == link.LinkId);

    /// <summary>Applies a revocation noted in the link row, once per link.</summary>
    /// <returns>True when it ended the sessions now</returns>
    public async Task<bool> ApplyRevocationAsync(CancellationToken cancellationToken) =>
        await ApplyRevocationAsync(await links.ReadAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// The link was revoked. With the library's sessions every session ends, also those signed in with the own password; in an app
    /// with sessions of its own only the derived ones.
    /// </summary>
    public async Task LinkRevokedAsync(Guid linkId)
    {
        if (await IsRevocationAppliedAsync(linkId))
        {
            return;
        }

        attempts.Clear();
        using (await attempts.EnterAsync(CancellationToken.None))
        {
            if (await IsRevocationAppliedAsync(linkId))
            {
                return;
            }

            await sessions.RevokeForLinkAsync();
            await rows.MarkRevocationAppliedAsync(linkId, await LinkEndNoticeAsync(linkId));
        }

        logger.LogWarning("The link was revoked at the source; what follows the source ended");
    }

    // A link that is gone was disconnected in this app, by the owner.
    private async Task<SignInHouseNotice?> LinkEndNoticeAsync(Guid linkId) =>
        sessions.ReportsLinkEnd && await links.ReadAsync(CancellationToken.None) is { } link && link.LinkId == linkId
            ? new SignInHouseNotice(Guid.NewGuid(), link.SourceName, Now())
            : null;

    /// <summary>Asks the source for the status and applies the answer, in an app with sessions of its own also the number of the credentials.</summary>
    /// <param name="link">The link to ask over</param>
    /// <param name="row">The derived session asked about; null for a question without a reference</param>
    /// <param name="request">The question</param>
    /// <param name="kind">Its kind</param>
    public async Task<SignInCallResult> AskAsync(SignInActiveLink link, SignInDerivedSession? row, SignInStatusRequest request, SignInKind kind)
    {
        // Read before the question: an answer that another one overtook does not count.
        var known = sessions.FollowsCredentials ? await sessions.CredentialVersionAsync(link.LinkId) : null;
        request.WantsCredentialVersion = sessions.FollowsCredentials;
        var call = await source.StatusAsync(link, request, kind);
        await ApplyAsync(link.LinkId, row, call);
        if (sessions.FollowsCredentials && call.Result.CredentialVersion is { } version)
        {
            return call with { DroppedAttempts = await sessions.FollowCredentialsAsync(link, known, version) };
        }

        return call;
    }

    /// <summary>Applies what a call to the source said.</summary>
    /// <param name="linkId">The link that was asked</param>
    /// <param name="row">The derived session asked about; null for a question without a reference</param>
    /// <param name="call">The answer</param>
    public async Task ApplyAsync(Guid linkId, SignInDerivedSession? row, SignInCallResult call)
    {
        var now = Now();
        var result = call.Result;
        if (call.TokenRefused)
        {
            await sessions.RevokeDerivedAsync();
            return;
        }

        if (result.Kind == SignInResultKind.Revoked)
        {
            await LinkRevokedAsync(linkId);
        }
        else if (row is not null && result.Kind == SignInResultKind.Ended)
        {
            await sessions.RevokeAsync(row.SessionId);
        }
        else if (row is not null && result is { Kind: SignInResultKind.Alive, Remaining: { } remaining })
        {
            var ends = now + remaining;
            await rows.ConfirmSessionAsync(row.SessionId, now, ends < row.SourceEndsUtc ? ends : row.SourceEndsUtc);
        }

        if (result.Kind is SignInResultKind.Alive or SignInResultKind.Ended || result.SinceSignOutEverywhere is not null)
        {
            await sessions.SignedOutEverywhereAsync(linkId, result.SinceSignOutEverywhere is { } since ? now - since : null);
        }
    }

    /// <summary>Removes what is kept about derived sessions that have ended for good.</summary>
    public Task TidyAsync() => sessions.TidyAsync();

    /// <summary>
    /// Deletes the attempt cookies of this app's link that lead to nothing any more: no open attempt and no session opened from it. The
    /// others stay, so a second window keeps its attempt and a sign-out still reaches a session whose finish answer is under way.
    /// Cookies of another link, such as those of another app on this host, are not touched; their five minutes end them.
    /// </summary>
    public async Task DropStaleCookiesAsync(HttpContext context, CancellationToken cancellationToken)
    {
        if ((await links.ReadAsync(cancellationToken))?.LinkId is not { } linkId)
        {
            return;
        }

        var mode = options.Value.Hosting.Mode;
        var gone = SignInAttemptCookie.Held(context, mode, linkId)
            .Select(held => held.AttemptId)
            .Where(attemptId => attempts.Find(attemptId, Now()) is null)
            .ToList();
        if (gone.Count == 0)
        {
            return;
        }

        var opened = await rows.ListOpenedAttemptsAsync(gone, cancellationToken);
        foreach (var attemptId in gone.Except(opened))
        {
            SignInAttemptCookie.Delete(context, mode, linkId, attemptId);
        }
    }

    private async Task<bool> IsRevocationAppliedAsync(Guid linkId) =>
        (await rows.ReadMarkAsync(CancellationToken.None))?.RevokedLinkId == linkId;

    private async Task<bool> ApplyRevocationAsync(AppLinkSource? link, CancellationToken cancellationToken)
    {
        if (link?.State != AppLinkLinkState.Revoked
            || (await rows.ReadMarkAsync(cancellationToken))?.RevokedLinkId == link.LinkId)
        {
            return false;
        }

        await LinkRevokedAsync(link.LinkId);
        return true;
    }

    private static bool Holds(SignInDerivedSession row, AppLinkSource? link, DateTime now) =>
        link?.LinkId == row.LinkId && link.State is AppLinkLinkState.Preview or AppLinkLinkState.Active
        && now < row.SourceEndsUtc && SignInLimits.IsWithin(row.ConfirmedUtc, now, SignInLimits.OfflineGrace);

    private Task<bool> ClaimAsync(SignInDerivedSession? row, DateTime now) =>
        row is null
            ? rows.ClaimLinkAskAsync(now, SignInLimits.StatusInterval)
            : rows.ClaimSessionAskAsync(row.SessionId, now, SignInLimits.StatusInterval);

    private string? Reference(string protectedReference) =>
        protector.Unprotect(protectedReference) is { } bytes ? Encoding.UTF8.GetString(bytes) : null;

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
