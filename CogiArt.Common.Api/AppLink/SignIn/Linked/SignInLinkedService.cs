// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Start and finish of a sign-in with the source, and of a proof the owner gives there for one session of this app. A
/// derived session is not fresh by its sign-in (its authentication time is the epoch) and ends at the latest with the source's session.
/// </summary>
/// <param name="links">The link row</param>
/// <param name="keeper">Applies the source's answers</param>
/// <param name="rows">The sign-in rows</param>
/// <param name="source">The source's sign-in routes</param>
/// <param name="attempts">The open attempts</param>
/// <param name="sessions">The sessions the sign-in works on</param>
/// <param name="protector">Protects the session reference</param>
/// <param name="options">The hosting mode</param>
/// <param name="time">The clock</param>
public sealed class SignInLinkedService(
    SignInLinkReader links,
    SignInSessionKeeper keeper,
    ISignInLinkedRepository rows,
    SignInSourceClient source,
    SignInAttemptStore attempts,
    ISignInLinkedSessions sessions,
    AppLinkSecretProtector protector,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time)
{
    /// <param name="callerAddress">The address the request came from; it shares its few open attempts</param>
    /// <param name="cancellationToken">Cancels the work</param>
    public Task<SignInStartOutcome> StartAsync(string callerAddress, CancellationToken cancellationToken) =>
        StartAsync(callerAddress, null, cancellationToken);

    /// <summary>
    /// Asks for the owner's proof at the source. The question of the start announces the attempt there, so the source shows only requests
    /// this server made.
    /// </summary>
    /// <param name="sessionId">The app's session that asks, not a restricted one</param>
    /// <param name="callerAddress">The address the request came from</param>
    /// <param name="cancellationToken">Cancels the work</param>
    public Task<SignInStartOutcome> StartFreshAsync(Guid sessionId, string callerAddress, CancellationToken cancellationToken) =>
        StartAsync(callerAddress, sessionId, cancellationToken);

    private async Task<SignInStartOutcome> StartAsync(string callerAddress, Guid? provingSession, CancellationToken cancellationToken)
    {
        var kind = provingSession is null ? SignInKind.Open : SignInKind.Fresh;
        var attemptId = Guid.NewGuid();
        var verifier = SignInVerifier.Create();
        var generation = attempts.Generation;
        await keeper.ApplyRevocationAsync(cancellationToken);
        var row = await links.ReadAsync(cancellationToken);
        if (await keeper.HasEndedAsync(row, cancellationToken))
        {
            return Refused(SignInStartReasons.LinkEnded);
        }

        var link = await keeper.UsableAsync(row, cancellationToken);
        if (link is null || !MaySignInOver(link) || await sessions.OwnerStampAsync(cancellationToken) is null)
        {
            return Refused(SignInStartReasons.NotLinked);
        }

        if (!await keeper.DeliverSignOffsAsync(cancellationToken))
        {
            return Refused(SignInStartReasons.SignOutPending);
        }

        var call = await keeper.AskAsync(
            link,
            null,
            new SignInStatusRequest
            {
                // The question of a sign-in names no attempt; the one of a proof announces its own.
                AttemptId = kind == SignInKind.Fresh ? attemptId : Guid.NewGuid(), Kind = SignInKinds.Text(kind),
                VerifierHash = kind == SignInKind.Fresh ? verifier.Hash() : null,
            },
            kind);
        if (call.TokenRefused || call.Result.Kind == SignInResultKind.Revoked)
        {
            return Refused(call.TokenRefused ? SignInStartReasons.NotLinked : SignInStartReasons.LinkEnded);
        }

        if (call.Result.Kind != SignInResultKind.Alive)
        {
            return Refused(
                call.Result.Kind != SignInResultKind.Ended ? SignInStartReasons.Unreachable
                : kind == SignInKind.Fresh && await SignsInAsync(link) ? SignInStartReasons.NoProof
                : SignInStartReasons.NoRight);
        }

        var attempt = new SignInAttempt(attemptId, link.LinkId, verifier.Hash(), Now(), callerAddress, kind, provingSession);
        // Its own question may have brought new credentials and dropped the attempts from before; any other drop still counts.
        var admission = attempts.TryAdd(attempt, call.DroppedAttempts ? generation + 1 : generation);
        if (admission != SignInAttemptAdmission.Added)
        {
            return Refused(admission == SignInAttemptAdmission.Full ? SignInStartReasons.TooMany : SignInStartReasons.SignOutPending);
        }

        return new SignInStartOutcome
        {
            Answer = new SignInStartAnswer(
                attempt.Id, SignInRequest.Create(link.LinkId, attempt.Id, verifier, kind).Format(),
                SignInPages.HouseAddress(link.Address, options.Value.Hosting.IsServer)),
            Verifier = verifier.Format(),
            LinkId = link.LinkId,
        };
    }

    /// <param name="http">The request; it carries the attempt cookie and gets the session cookie</param>
    /// <param name="attemptId">The attempt</param>
    /// <param name="release">The source's release value</param>
    /// <param name="cancellationToken">Cancels the work</param>
    /// <returns>With no refusal this browser is signed in now, or its session is fresh; the kind of the stored attempt says which</returns>
    public async Task<SignInFinishOutcome> FinishAsync(HttpContext http, Guid attemptId, string release, CancellationToken cancellationToken)
    {
        var mode = options.Value.Hosting.Mode;
        if (attempts.Find(attemptId, Now()) is not { } attempt
            || SignInVerifier.Parse(SignInAttemptCookie.Read(http, mode, attempt.LinkId, attemptId)) is not { } verifier
            || !verifier.Matches(attempt.VerifierHash))
        {
            return Unfinished(SignInFinishReasons.StartAgain);
        }

        var row = await links.ReadAsync(cancellationToken);
        if (await keeper.HasEndedAsync(row, cancellationToken))
        {
            return Unfinished(SignInFinishReasons.LinkEnded);
        }

        var link = await keeper.UsableAsync(row, cancellationToken);
        if (link is null || link.LinkId != attempt.LinkId || !MaySignInOver(link))
        {
            return Unfinished(SignInFinishReasons.StartAgain);
        }

        // Only for an attempt of this browser over the present link, so a foreign finish learns nothing about a session.
        if (attempt.Kind == SignInKind.Fresh)
        {
            if (await sessions.CurrentSessionAsync(http, cancellationToken) is not { Restricted: false } session
                || session.Id != attempt.SessionId)
            {
                return Unfinished(SignInFinishReasons.StartAgain);
            }
        }
        else if (await sessions.HasSessionAsync(http))
        {
            attempts.Remove(attemptId);
            SignInAttemptCookie.Delete(http, mode, attempt.LinkId, attemptId);
            return new SignInFinishOutcome(null);
        }

        if (!await keeper.DeliverSignOffsAsync(cancellationToken))
        {
            return Unfinished(SignInFinishReasons.Unreachable);
        }

        if (await sessions.OwnerStampAsync(cancellationToken) is not { } ownerStamp || SignInReleaseValue.Parse(release) is null)
        {
            return Unfinished(SignInFinishReasons.StartAgain);
        }

        var acceptsRestricted = attempt.Kind == SignInKind.Open && sessions.AcceptsRestricted;
        var call = await source.CollectAsync(
            link,
            new SignInCollectRequest
            {
                AttemptId = attemptId, Kind = SignInKinds.Text(attempt.Kind), Verifier = verifier.Format(), ReleaseValue = release,
                AcceptsRestricted = acceptsRestricted,
            },
            attempt.Kind);
        if (call.TokenRefused || call.Result.Kind == SignInResultKind.Revoked)
        {
            await keeper.ApplyAsync(link.LinkId, null, call);
            return Unfinished(call.TokenRefused ? SignInFinishReasons.StartAgain : SignInFinishReasons.LinkEnded);
        }

        // As at the start: an answer that cannot be believed is none from the source.
        if (call.Result.Kind is SignInResultKind.Unreachable or SignInResultKind.Unreadable)
        {
            return Unfinished(SignInFinishReasons.Unreachable);
        }

        if (call.Result is not { Kind: SignInResultKind.Alive, SessionReference: { } reference, Remaining: { } remaining }
            || (call.Result.Restricted && !acceptsRestricted)
            || !(attempt.Kind == SignInKind.Fresh
                ? await ConfirmAsync(attempt)
                : await OpenAsync(http, link, attempt, ownerStamp, reference, remaining, call.Result.Restricted)))
        {
            return Unfinished(SignInFinishReasons.StartAgain);
        }

        SignInAttemptCookie.Delete(http, mode, attempt.LinkId, attemptId);
        return new SignInFinishOutcome(null, attempt.Kind);
    }

    // The reference of the proof is not kept: at the source it is over already. The app itself refuses an ended or restricted session.
    private async Task<bool> ConfirmAsync(SignInAttempt attempt)
    {
        using (await attempts.EnterAsync(CancellationToken.None))
        {
            return (await rows.ListSignOffsAsync(CancellationToken.None)).Count == 0 && attempts.Remove(attempt.Id)
                && attempt.SessionId is { } sessionId && await sessions.ConfirmAtSourceAsync(sessionId, Now());
        }
    }

    private async Task<bool> OpenAsync(
        HttpContext http, SignInActiveLink link, SignInAttempt attempt, string ownerStamp, string reference, TimeSpan remaining,
        bool restricted)
    {
        var now = Now();
        var sourceEnds = now + remaining;
        var sessionId = Guid.NewGuid();
        var mark = new SignInDerivedSession
        {
            SessionId = sessionId, LinkId = link.LinkId, AttemptId = attempt.Id, Kind = SignInKind.Open, VerifierHash = attempt.VerifierHash,
            ProtectedReference = protector.Protect(Encoding.UTF8.GetBytes(reference)), ConfirmedUtc = now, SourceEndsUtc = sourceEnds,
            AskedUtc = now,
        };
        string? secret;
        using (await attempts.EnterAsync(CancellationToken.None))
        {
            if ((await rows.ListSignOffsAsync(CancellationToken.None)).Count > 0 || !attempts.Remove(attempt.Id)
                || (secret = await sessions.AddAsync(http, sessionId, sourceEnds, ownerStamp, restricted)) is null)
            {
                return false;
            }

            await rows.AddSessionAsync(mark);
        }

        await sessions.SignInAsync(http, sessionId, secret);
        return true;
    }

    // The source answers a missing right and a proof it does not give alike; the question of a sign-in tells them apart.
    private async Task<bool> SignsInAsync(SignInActiveLink link)
    {
        var call = await source.StatusAsync(
            link, new SignInStatusRequest { AttemptId = Guid.NewGuid(), Kind = SignInKinds.Text(SignInKind.Open) }, SignInKind.Open);
        return call is { TokenRefused: false, Result.Kind: SignInResultKind.Alive };
    }

    // On a server the sign-in runs only over a link to a source on that very server.
    private bool MaySignInOver(SignInActiveLink link) => !options.Value.Hosting.IsServer || link.SameServer;

    private static SignInFinishOutcome Unfinished(string reason) => new(reason);

    private static SignInStartOutcome Refused(string reason) => new() { Refusal = reason };

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
