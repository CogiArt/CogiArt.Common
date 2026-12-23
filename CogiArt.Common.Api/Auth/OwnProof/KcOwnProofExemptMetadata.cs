// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.OwnProof;

/// <summary>
/// Marks the step that finishes what an earlier proven request of the same session began (confirming a new authenticator): with
/// <see cref="KcAuthOptions.OwnProofPerAction"/> it needs neither a proof nor a fresh sign-in.
/// </summary>
internal sealed class KcOwnProofExemptMetadata
{
    public static readonly KcOwnProofExemptMetadata Instance = new();

    private KcOwnProofExemptMetadata()
    {
    }
}
