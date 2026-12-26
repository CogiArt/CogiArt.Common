// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// Self-committing access to the owner's second factor (the authenticator columns of the owner row and the recovery codes). Every use of a
/// code is a conditional update, so a time step or a recovery code is never accepted twice, also not by two parallel requests. Writes take
/// no cancellation token.
/// </summary>
/// <summary>
/// The three changes happen only while the credential version is still the one the request was checked against and the session that makes
/// the change is active; otherwise they answer false and change nothing.
/// </summary>
public interface IOwnerSecondFactorRepository
{
    /// <summary>Stores the step as the last accepted one, only while an authenticator is set up and no later step was accepted.</summary>
    Task<bool> TryAcceptTotpStepAsync(long step);

    /// <summary>Sets up the authenticator, replaces the recovery codes and revokes every other session and every paired device (Devices area), in one transaction.</summary>
    Task<bool> EnableTotpAsync(
        long verifiedCredentialVersion, string protectedSecret, long confirmedStep, DateTime enrolledUtc, IReadOnlyList<OwnerRecoveryCode> recoveryCodes,
        Guid keptSessionId);

    /// <summary>Removes the authenticator and every recovery code and revokes every other session and every paired device (Devices area), in one transaction.</summary>
    Task<bool> DisableTotpAsync(long verifiedCredentialVersion, DateTime disabledUtc, Guid keptSessionId);

    /// <summary>Replaces every recovery code, while an authenticator is set up.</summary>
    Task<bool> ReplaceRecoveryCodesAsync(
        long verifiedCredentialVersion, IReadOnlyList<OwnerRecoveryCode> recoveryCodes, DateTime replacedUtc, Guid sessionId);

    Task<IReadOnlyList<OwnerRecoveryCode>> ListUnusedRecoveryCodesAsync(CancellationToken cancellationToken);

    /// <summary>Marks one recovery code as used, only while it is unused, and removes the owner's passkeys in the same transaction.</summary>
    /// <param name="id">The code</param>
    /// <param name="usedUtc">The moment</param>
    /// <param name="device">The device and address of the request, for the sign-in log</param>
    Task<bool> TryUseRecoveryCodeAsync(Guid id, DateTime usedUtc, SignInDevice? device = null);
}