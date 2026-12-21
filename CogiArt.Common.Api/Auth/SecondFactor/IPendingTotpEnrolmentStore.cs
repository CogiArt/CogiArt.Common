// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// The authenticator set-ups that wait for their confirming code, in memory only (a restart forgets them). One set-up per key (the
/// session id, or the one key of the first setup); a new set-up under a key replaces the old one.
/// </summary>
public interface IPendingTotpEnrolmentStore
{
    void Put(string key, PendingTotpEnrolment enrolment);

    /// <summary>Counts one attempt and returns the set-up, under one lock; an expired or used-up set-up is removed and null returned.</summary>
    PendingTotpEnrolment? ReserveAttempt(string key, DateTime nowUtc);

    /// <summary>Removes exactly this set-up, so only one of two parallel confirmations finishes it.</summary>
    bool TryRemove(string key, PendingTotpEnrolment enrolment);
}