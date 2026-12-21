// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Accounts;

/// <summary>
/// Access to the single owner row. Writes after a successful check take no cancellation token.
/// </summary>
public interface IOwnerAccountRepository
{
    Task<OwnerAccount?> FindAsync(CancellationToken cancellationToken);

    /// <summary>Adds the owner (and its first recovery codes) only while none exists; false when another setup came first.</summary>
    Task<bool> TryAddAsync(OwnerAccount owner, IReadOnlyList<OwnerRecoveryCode> recoveryCodes);

    /// <summary>Stores a new password hash and revokes every other session and every paired device (Devices area), in one transaction.</summary>
    Task<bool> SavePasswordAsync(string passwordHash, DateTime changedUtc, Guid keptSessionId);

    /// <summary>Replaces the hash after a rehash, only while it is still <paramref name="verifiedPasswordHash"/>.</summary>
    Task<bool> SavePasswordHashAsync(string verifiedPasswordHash, string passwordHash);
}