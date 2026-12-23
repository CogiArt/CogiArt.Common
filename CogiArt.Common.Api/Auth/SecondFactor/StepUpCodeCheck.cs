// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// The one check of a protected change of a signed-in session (step-up, replacing or removing the authenticator, new recovery codes): the
/// attempt is counted on the step-up brake of the session before anything is checked, a locked brake refuses it, then the other secret
/// (if any) and the code are checked and the code's step is stored atomically, so a code is used once. A refusal is written to the sign-in
/// log; a success clears the brake of the session. A session of the shared sign-in also counts on one brake all such sessions share,
/// and its wrong own password on the password way. Ported from the reference app.
/// </summary>
public sealed class StepUpCodeCheck(
    OwnerSecondFactor secondFactor, IOwnerSecondFactorRepository factors, IAuthThrottleRepository throttle, SignInEventRecorder events,
    IOptions<CogiArtCommonOptions> options)
{
    /// <returns>Null when the check passed; otherwise the refusal</returns>
    public async Task<SecondFactorOutcome?> CheckAsync(OwnerAccount owner, StepUpCodeAttempt attempt, DateTime nowUtc)
    {
        var serverMode = options.Value.Hosting.IsServer;
        var own = AuthThrottleCounters.ForStepUp(attempt.SessionId, serverMode && options.Value.Auth.OwnProofPerAction);
        IReadOnlyList<AuthThrottleCounter> counters = attempt.Derived
            ? [.. own, AuthThrottleCounters.ForDerivedStepUp(serverMode)]
            : own;
        var reservation = await throttle.ReserveAsync(counters, [], nowUtc);
        if (reservation.RetryAfter is { } retryAfter)
        {
            return new SecondFactorOutcome(SecondFactorResult.Locked, retryAfter);
        }

        var otherRight = attempt.OtherSecretRight?.Invoke() ?? true;
        var step = attempt.CodeNeeded && otherRight ? secondFactor.MatchTotp(owner, attempt.Code, nowUtc) : null;
        var codeRight = !attempt.CodeNeeded || (step is not null && await factors.TryAcceptTotpStepAsync(step.Value));
        if (!otherRight && attempt.Derived)
        {
            // A wrong own password is a password guess: it also counts on the password way. That way's lock is not asked here, so
            // nobody without a session can hold the owner's step-up.
            var way = await throttle.ReserveAsync(
                AuthThrottleCounters.ForPassword(attempt.Device.Ip, options.Value.Hosting.IsServer), [], nowUtc);
            reservation = reservation with { LockedScopes = [.. reservation.LockedScopes, .. way.LockedScopes] };
        }

        if (!otherRight || !codeRight)
        {
            await events.RecordFailureAsync(attempt.Kind, MethodOf(attempt), attempt.Device, attempt.SessionId, reservation);
            var used = otherRight && attempt.OtherSecretRight is not null && secondFactor.IsTotpCode(owner, attempt.Code, nowUtc);
            return new SecondFactorOutcome(used ? SecondFactorResult.CodeUsed : SecondFactorResult.Refused);
        }

        await throttle.ClearAsync(counters);
        return null;
    }

    public static OwnerAuthMethod MethodOf(StepUpCodeAttempt attempt) =>
        attempt.CodeNeeded ? OwnerAuthMethod.PasswordTotp : OwnerAuthMethod.Password;
}