// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>Marks a route whose own proof may be a passkey (<see cref="KcPasskeyProof.AllowPasskeyProof"/>).</summary>
public sealed class KcPasskeyProofMetadata
{
    public static readonly KcPasskeyProofMetadata Instance = new();

    private KcPasskeyProofMetadata()
    {
    }
}
