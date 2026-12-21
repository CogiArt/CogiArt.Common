// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// An authenticator set-up that waits for its confirming code; kept in memory only. The string form prints neither the secret nor the id.
/// </summary>
/// <param name="Base32Secret">The new secret in Base32, shown once to the owner</param>
/// <param name="ExpiresUtc">After this moment the set-up is gone</param>
/// <param name="EnrolmentId">The random id the setup of the server mode names with its code; null for a signed-in session</param>
public sealed record PendingTotpEnrolment(string Base32Secret, DateTime ExpiresUtc, string? EnrolmentId)
{
    public override string ToString() => nameof(PendingTotpEnrolment);
}