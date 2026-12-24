// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>Stores the linked side's sign-in rows and reads the owner sessions they need. Every call commits at once.</summary>
public interface ISignInLinkedRepository
{
    Task AddSessionAsync(SignInDerivedSession row);

    Task<SignInDerivedSession?> FindSessionAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <returns>Those of these attempts a session was opened from</returns>
    Task<List<Guid>> ListOpenedAttemptsAsync(IReadOnlyCollection<Guid> attemptIds, CancellationToken cancellationToken);

    Task<SignInDerivedSession?> FindSessionByAttemptAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Claims the next question of a derived session in one conditional statement.</summary>
    Task<bool> ClaimSessionAskAsync(Guid sessionId, DateTime nowUtc, TimeSpan interval);

    Task ConfirmSessionAsync(Guid sessionId, DateTime confirmedUtc, DateTime sourceEndsUtc);

    Task<SignInLinkMark?> ReadMarkAsync(CancellationToken cancellationToken);

    /// <summary>Claims the next question without a reference.</summary>
    Task<bool> ClaimLinkAskAsync(DateTime nowUtc, TimeSpan interval);

    /// <summary>Notes that the end of the link was applied here and, in the same transaction, the open notice of it.</summary>
    /// <param name="linkId">The ended link</param>
    /// <param name="notice">Null when nothing is to be told; else the app has the sign-out state of sessions of its own</param>
    Task MarkRevocationAppliedAsync(Guid linkId, SignInHouseNotice? notice);

    /// <summary>Revokes every active owner session that has a derived mark.</summary>
    Task EndDerivedAsync(DateTime nowUtc);

    /// <summary>The owner's proof at the source, for one active derived session that is not restricted.</summary>
    /// <returns>True when the session is fresh now</returns>
    Task<bool> ConfirmAtSourceAsync(Guid sessionId, DateTime confirmedUtc);

    /// <summary>
    /// Revokes every active owner session opened at or before <paramref name="createdUntilUtc"/>, and with it the emergency links created by
    /// then and the session of a used one.
    /// </summary>
    Task EndOpenedUntilAsync(DateTime createdUntilUtc, DateTime nowUtc);

    /// <summary>Removes the rows of derived sessions whose latest end has passed; null removes all.</summary>
    Task RemoveDerivedRowsAsync(DateTime? endedBeforeUtc);

    Task AddSignOffAsync(SignInPendingSignOff signOff);

    Task<List<SignInPendingSignOff>> ListSignOffsAsync(CancellationToken cancellationToken);

    Task RemoveSignOffAsync(Guid id);
}
