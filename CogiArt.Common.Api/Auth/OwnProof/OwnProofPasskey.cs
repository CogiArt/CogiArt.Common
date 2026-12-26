// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace CogiArt.Common.Api.Auth.OwnProof;

/// <summary>A passkey as own proof. The string form prints no member.</summary>
/// <param name="ChallengeId">The id of the challenge made for this request</param>
/// <param name="Credential">The browser's answer in its JSON form</param>
public sealed record OwnProofPasskey(string? ChallengeId = null, JsonElement Credential = default)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
