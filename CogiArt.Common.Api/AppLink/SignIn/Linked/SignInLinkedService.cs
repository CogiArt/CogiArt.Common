// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Start and finish of a sign-in with the source. A derived session is never fresh (its authentication time is the epoch) and ends at
/// the latest with the source's session.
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
    public async Task<SignInStartOutcome> StartAsync(string callerAddress, CancellationToken cancellationToken)
    {
        var generation = attempts.Generation;
        await keeper.ApplyRevocationAsync(cancellationToken);
        var link = await keeper.UsableAsync(await links.ReadAsync(cancellationToken), cancellationToken);
        if (link is null || !MaySignInOver(link) || await sessions.OwnerStampAsync(cancellationToken) is null)
        {
            return Refused(SignInStartReasons.NotLinked);
        }

        if (!await keeper.DeliverSignOffsAsync(cancellationToken))
        {
            return Refused(SignInStartReasons.SignOutPending);
        }

        var call = await source.StatusAsync(
            link, new SignInStatusRequest { AttemptId = Guid.NewGuid(), Kind = SignInKinds.Text(SignInKind.Open) }, SignInKind.Open);
        await keeper.ApplyAsync(link.LinkId, null, call);
        if (call.TokenRefused || call.Result.Kind == SignInResultKind.Revoked)
        {
            return Refused(SignInStartReasons.NotLinked);
        }

        if (call.Result.Kind != SignInResultKind.Alive)
        {
            return Refused(call.Result.Kind == SignInResultKind.Ended ? SignInStartReasons.NoRight : SignInStartReasons.Unreachable);
        }

        var verifier = SignInVerifier.Create();
        var attempt = new SignInAttempt(Guid.NewGuid(), link.LinkId, verifier.Hash(), Now(), callerAddress);
        var admission = attempts.TryAdd(attempt, generation);
        if (admission != SignInAttemptAdmission.Added)
        {
            return Refused(admission == SignInAttemptAdmission.Full ? SignInStartReasons.TooMany : SignInStartReasons.SignOutPending);
        }

        return new SignInStartOutcome
        {
            Answer = new SignInStartAnswer(attempt.Id, SignInRequest.Create(link.LinkId, attempt.Id, verifier, SignInKind.Open).Format()),
            Verifier = verifier.Format(),
        };
    }

    /// <param name="http">The request, which gets the session cookie</param>
    /// <param name="attemptId">The attempt</param>
    /// <param name="cookie">The verifier of this browser's attempt cookie</param>
    /// <param name="release">The source's release value</param>
    /// <returns>True when this browser is signed in now</returns>
    public async Task<bool> FinishAsync(
        HttpContext http, Guid attemptId, string? cookie, string release, CancellationToken cancellationToken)
    {
        if (attempts.Find(attemptId, Now()) is not { } attempt
            || SignInVerifier.Parse(cookie) is not { } verifier || !verifier.Matches(attempt.VerifierHash))
        {
            return false;
        }

        if (await sessions.HasSessionAsync(http))
        {
            attempts.Remove(attemptId);
            return true;
        }

        if (!await keeper.DeliverSignOffsAsync(cancellationToken))
        {
            return false;
        }

        var link = await keeper.UsableAsync(await links.ReadAsync(cancellationToken), cancellationToken);
        if (link is null || link.LinkId != attempt.LinkId || !MaySignInOver(link)
            || await sessions.OwnerStampAsync(cancellationToken) is not { } ownerStamp || SignInReleaseValue.Parse(release) is null)
        {
            return false;
        }

        var call = await source.CollectAsync(
            link,
            new SignInCollectRequest
            {
                AttemptId = attemptId, Kind = SignInKinds.Text(SignInKind.Open), Verifier = verifier.Format(), ReleaseValue = release,
                AcceptsRestricted = sessions.AcceptsRestricted,
            },
            SignInKind.Open);
        if (call.TokenRefused || call.Result.Kind == SignInResultKind.Revoked)
        {
            await keeper.ApplyAsync(link.LinkId, null, call);
            return false;
        }

        return call.Result is { Kind: SignInResultKind.Alive, SessionReference: { } reference, Remaining: { } remaining }
            && (!call.Result.Restricted || sessions.AcceptsRestricted)
            && await OpenAsync(http, link, attempt, ownerStamp, reference, remaining, call.Result.Restricted);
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

    // On a server the sign-in runs only over a link to a source on that very server.
    private bool MaySignInOver(SignInActiveLink link) => !options.Value.Hosting.IsServer || link.SameServer;

    private static SignInStartOutcome Refused(string reason) => new() { Refusal = reason };

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
