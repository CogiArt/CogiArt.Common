// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// Self-committing access to the server-side owner sessions. A session is found by the hash of the id in its cookie; ending a session
/// writes its revocation time, and only the sweep deletes rows. Writes after a successful check take no cancellation token.
/// </summary>
public interface IOwnerSessionRepository
{
    /// <summary>
    /// Adds the session in one transaction that locks the owner row: only while the stored credential version is still
    /// <paramref name="verifiedCredentialVersion"/>; the replaced session is revoked first; over <paramref name="maxActive"/> the longest unused
    /// sessions are revoked (for a restricted session only restricted ones). The first unrestricted session from the house, while the own
    /// door is closed, removes the owner's sign-in in this app and ends the sessions opened with it; those from the house stay.
    /// </summary>
    /// <param name="session">The new session</param>
    /// <param name="verifiedCredentialVersion">The credential version the sign-in was checked against</param>
    /// <param name="maxActive">How many sessions may be active</param>
    /// <param name="replacedSessionId">The session this one takes the place of; null for none</param>
    /// <param name="ownSignInSeen">For a session from the house: the owner still had a password in this app when the version was read. Then
    /// a version raised since only by that removal still counts</param>
    /// <param name="recoveryCodeId">The recovery code the session is opened with: used up, every other session ended, the passkeys
    /// removed and the waiting link codes of a source deleted in the same transaction; without a session none of it happens. Null for any other way</param>
    /// <returns>False when no owner exists, the credential version changed meanwhile, a password-only session is asked for an owner with an
    /// authenticator, a restricted session finds too few restricted sessions to push out, or the recovery code was used meanwhile</returns>
    Task<bool> AddAsync(
        OwnerSession session, long verifiedCredentialVersion, int maxActive, Guid? replacedSessionId, bool ownSignInSeen = false,
        Guid? recoveryCodeId = null);

    /// <summary>The session with this hash that is active at <paramref name="nowUtc"/>, or null.</summary>
    Task<OwnerSession?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Whether the session with this id is active at <paramref name="nowUtc"/> (a device pairing code dies with its session).</summary>
    Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Writes the last use and the new idle end, only when the session was last seen before <paramref name="seenBeforeUtc"/>.</summary>
    Task TouchAsync(Guid id, DateTime seenUtc, DateTime idleExpiresUtc, DateTime seenBeforeUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Renews the freshness of an active session after a step-up; nothing else changes. False also for the session of an emergency link,
    /// which no proof makes fresh.
    /// </summary>
    Task<bool> RenewAuthenticationAsync(Guid id, DateTime authenticatedUtc);

    /// <summary>
    /// Revokes one active session and deletes the waiting link codes of a source under the lock of the owner row; connected apps and the
    /// credential version stay. The session ends first and by itself: when the codes cannot be deleted, it has ended all the same, the
    /// problem is logged and a code is left to its own end. In a transaction of the caller both belong to that transaction.
    /// </summary>
    /// <returns>True when the session was active</returns>
    Task<bool> RevokeAsync(Guid id, DateTime revokedUtc);

    /// <summary>
    /// Revokes every active session except <paramref name="keptSessionId"/> and raises the credential version, in one transaction or in the
    /// one of the caller.
    /// </summary>
    Task<int> RevokeOthersAsync(Guid? keptSessionId, DateTime revokedUtc);

    /// <summary>Deletes every session that ended before <paramref name="cutoffUtc"/>.</summary>
    Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}