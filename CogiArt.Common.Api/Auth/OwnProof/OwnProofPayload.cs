// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Common.Api.Auth.OwnProof;

/// <summary>What a proof header carries. The string form prints no member.</summary>
/// <param name="Password">The owner's password</param>
/// <param name="Code">The authenticator code, when one is set up</param>
/// <param name="Passkey">A passkey in place of both</param>
public sealed record OwnProofPayload(string? Password = null, string? Code = null, OwnProofPasskey? Passkey = null)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
