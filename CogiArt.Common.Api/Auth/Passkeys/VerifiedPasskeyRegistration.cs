// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>An answer to adding a passkey that passed every check.</summary>
/// <param name="CredentialId">The credential id the authenticator chose</param>
/// <param name="PublicKey">The COSE public key</param>
/// <param name="UserHandle">The user handle it was made for</param>
/// <param name="SignCount">The first signature counter</param>
public sealed record VerifiedPasskeyRegistration(byte[] CredentialId, byte[] PublicKey, byte[] UserHandle, long SignCount)
{
    public override string ToString() => nameof(VerifiedPasskeyRegistration);
}
