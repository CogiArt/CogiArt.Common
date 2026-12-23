// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>A new authenticator set-up that waits for its code: the one answer that carries the secret. The string form never prints it.</summary>
/// <param name="Secret">The secret in Base32, to type into the app by hand</param>
/// <param name="OtpAuthUri">The <c>otpauth://</c> address the UI draws as a QR code</param>
/// <param name="ExpiresUtc">When the set-up ends unconfirmed</param>
/// <param name="EnrolmentId">The id the first setup of the server mode names with its code; null for a signed-in session</param>
/// <param name="OwnProof">Told only when true: losing the authenticator locks every sensitive action until the sign-in is reset</param>
public sealed record TotpEnrolmentResponse(string Secret, string OtpAuthUri, DateTime ExpiresUtc, string? EnrolmentId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool OwnProof = false)
{
    public override string ToString() => nameof(TotpEnrolmentResponse);
}