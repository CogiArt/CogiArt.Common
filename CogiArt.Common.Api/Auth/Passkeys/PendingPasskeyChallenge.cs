// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// A challenge that waits for the browser's answer. The options hold the random value; they are the only copy the answer is checked
/// against. The string form names the type only.
/// </summary>
/// <param name="SessionId">The session that asked</param>
/// <param name="CredentialVersion">The number of the owner row at that moment; a later change of the sign-in ends the challenge</param>
/// <param name="WaysBack">How often the owner had come back in with a recovery code; one more ends the challenge</param>
/// <param name="Action">The request it is for; null for adding a passkey</param>
/// <param name="OptionsJson">The options as they were sent to the browser</param>
/// <param name="ExpiresUtc">The end</param>
public sealed record PendingPasskeyChallenge(
    Guid SessionId, long CredentialVersion, int WaysBack, PasskeyAction? Action, string OptionsJson, DateTime ExpiresUtc)
{
    public override string ToString() => nameof(PendingPasskeyChallenge);
}
