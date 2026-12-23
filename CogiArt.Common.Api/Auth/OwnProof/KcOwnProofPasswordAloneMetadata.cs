// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.OwnProof;

/// <summary>
/// Marks the route that sets up an authenticator: an owner without one proves with the password alone. Every other proven route
/// demands the authenticator.
/// </summary>
internal sealed class KcOwnProofPasswordAloneMetadata
{
    public static readonly KcOwnProofPasswordAloneMetadata Instance = new();

    private KcOwnProofPasswordAloneMetadata()
    {
    }
}
