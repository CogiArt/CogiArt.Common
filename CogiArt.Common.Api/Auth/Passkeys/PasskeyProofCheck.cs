// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// The check of an own proof given with a passkey: the attempt is counted on the session's own passkey brake before anything is checked
/// (it never touches the brake of password and code, nor that one this), then the challenge is taken once and must have been made for
/// this session, this owner row, this method, path and content, then the relying party checks the answer, the signature counter must
/// grow, and the use is stored by a conditional update. A refusal is written to the sign-in log; a success clears the brake.
/// </summary>
public sealed class PasskeyProofCheck(
    PasskeyChallengeStore challenges, PasskeyRelyingParty relyingParty, IOwnerPasskeyRepository passkeys, IAuthThrottleRepository throttle,
    SignInEventRecorder events, TimeProvider time, IOptions<CogiArtCommonOptions> options)
{
    /// <returns>True when this route takes a passkey in this session</returns>
    internal async Task<bool> IsTakenAsync(HttpContext http) =>
        options.Value.Auth.PasskeyOrigin is not null
        && KcPasskeyProof.IsAllowed(http)
        && await KcRecoveryRestriction.OfAsync(http) == KcSessionRestriction.None;

    /// <returns>True when the owner could answer with a passkey here</returns>
    internal async Task<bool> IsOfferedAsync(HttpContext http) => await IsTakenAsync(http) && await passkeys.AnyAsync(http.RequestAborted);

    /// <returns>Null when the check passed; otherwise the refusal</returns>
    internal async Task<SecondFactorOutcome?> CheckAsync(
        HttpContext http, OwnerAccount owner, Guid sessionId, SignInDevice device, OwnProofPasskey proof)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var counters = AuthThrottleCounters.ForPasskey(sessionId);
        var reservation = await throttle.ReserveAsync(counters, [], now);
        if (reservation.RetryAfter is { } retryAfter)
        {
            return new SecondFactorOutcome(SecondFactorResult.Locked, retryAfter);
        }

        if (!await MatchesAsync(http, owner, sessionId, proof, now))
        {
            await events.RecordFailureAsync(SignInEventKind.ActionConfirmed, OwnerAuthMethod.Passkey, device, sessionId, reservation);
            return new SecondFactorOutcome(SecondFactorResult.Refused);
        }

        await throttle.ClearAsync(counters);
        return null;
    }

    private async Task<bool> MatchesAsync(HttpContext http, OwnerAccount owner, Guid sessionId, OwnProofPasskey proof, DateTime now)
    {
        // Without the request as it arrived there is nothing to compare; a null action would mean adding a passkey.
        if (KcPasskeyProof.ActionOf(http) is not { } action
            || challenges.Take(proof.ChallengeId, sessionId, action) is not { } challenge
            || challenge.CredentialVersion != owner.CredentialVersion
            || challenge.WaysBack != await passkeys.CountWaysBackAsync(http.RequestAborted)
            || relyingParty.ReadCredentialId(proof.Credential) is not { } credentialId
            || await passkeys.FindByCredentialIdAsync(credentialId, http.RequestAborted) is not { } passkey)
        {
            return false;
        }

        return await relyingParty.VerifyAssertionAsync(challenge.OptionsJson, proof.Credential, passkey, http.RequestAborted) is { } signCount
            && PasskeyRules.IsSignCountAcceptable(passkey.SignCount, signCount)
            && await passkeys.RecordUseAsync(passkey.Id, passkey.SignCount, signCount, now);
    }
}
