// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Throttle;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// The one place that builds and writes the rows of the sign-in log: the moment, the kind and outcome, the method when one applies, the
/// client address and device as <see cref="SignInDevice"/> carries them, and the session the step concerns. Nothing else reaches a row,
/// so no password, code, token or User-Agent can. A failed attempt that locked counters adds one lock row per locked scope. The write
/// does not depend on the caller's cancellation, and a failing write is logged by its exception type and never fails the step.
/// </summary>
/// <param name="repository">Stores the rows</param>
/// <param name="time">The moment of a row</param>
/// <param name="logger">Receives the type of an exception of a failed write</param>
public sealed class SignInEventRecorder(ISignInEventRepository repository, TimeProvider time, ILogger<SignInEventRecorder> logger)
{
    /// <param name="kind">What happened</param>
    /// <param name="outcome">How it ended</param>
    /// <param name="method">The sign-in method, when one applies</param>
    /// <param name="device">The device and address of the request</param>
    /// <param name="sessionId">The session the step concerns, when there is one</param>
    public async Task RecordAsync(SignInEventKind kind, SignInEventOutcome outcome, OwnerAuthMethod? method, SignInDevice device, Guid? sessionId)
    {
        try
        {
            await repository.AddAsync(new SignInEvent
            {
                Id = Guid.NewGuid(),
                OccurredUtc = time.GetUtcNow().UtcDateTime,
                Kind = kind,
                Outcome = outcome,
                Method = method,
                Ip = device.Ip,
                DevicePlatform = device.Platform,
                DeviceBrowser = device.Browser,
                SessionId = sessionId,
            });
        }
        catch (Exception exception)
        {
            logger.LogWarning("A sign-in event could not be written to the sign-in log ({ExceptionType})", exception.GetType().Name);
        }
    }

    /// <summary>Records a failed attempt counted by the brake, and one lock row for every scope it locked.</summary>
    public async Task RecordFailureAsync(
        SignInEventKind kind, OwnerAuthMethod? method, SignInDevice device, Guid? sessionId, AuthThrottleReservation reservation)
    {
        await RecordAsync(kind, SignInEventOutcome.Failed, method, device, sessionId);
        foreach (var scope in reservation.LockedScopes)
        {
            await RecordAsync(LockKind(scope), SignInEventOutcome.Failed, method, device, sessionId);
        }
    }

    private static SignInEventKind LockKind(AuthThrottleScope scope) => scope switch
    {
        AuthThrottleScope.PasswordPath => SignInEventKind.PasswordPathLocked,
        AuthThrottleScope.PasswordChange => SignInEventKind.PasswordChangeLocked,
        AuthThrottleScope.RecoveryPath => SignInEventKind.RecoveryPathLocked,
        AuthThrottleScope.StepUp => SignInEventKind.StepUpLocked,
        _ => SignInEventKind.AddressLocked,
    };
}