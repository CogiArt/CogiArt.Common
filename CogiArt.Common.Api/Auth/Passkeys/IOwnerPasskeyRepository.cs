// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// Self-committing access to the owner's passkeys. Adding and removing run under the lock of the owner row and only while the session
/// is active and the credential version is the one the request was proven against.
/// </summary>
public interface IOwnerPasskeyRepository
{
    /// <summary>The passkeys, the oldest first.</summary>
    Task<IReadOnlyList<OwnerPasskey>> ListAsync(CancellationToken cancellationToken);

    Task<bool> AnyAsync(CancellationToken cancellationToken);

    Task<OwnerPasskey?> FindByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken);

    /// <param name="passkey">The new passkey</param>
    /// <param name="verifiedCredentialVersion">The number the request was proven against</param>
    /// <param name="sessionId">The session that adds it</param>
    Task<PasskeyChange> AddAsync(OwnerPasskey passkey, long verifiedCredentialVersion, Guid sessionId);

    /// <param name="id">The passkey</param>
    /// <param name="verifiedCredentialVersion">The number the request was proven against</param>
    /// <param name="sessionId">The session that removes it</param>
    /// <param name="nowUtc">The moment</param>
    Task<PasskeyChange> RemoveAsync(Guid id, long verifiedCredentialVersion, Guid sessionId, DateTime nowUtc);

    /// <summary>Writes the new counter and the last use, only while the stored counter is still the one the answer was checked against.</summary>
    /// <returns>False when the passkey is gone or another use came first</returns>
    Task<bool> RecordUseAsync(Guid id, long expectedSignCount, long newSignCount, DateTime usedUtc);
}
