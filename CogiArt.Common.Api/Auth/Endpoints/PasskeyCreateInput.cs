// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The body of <c>POST api/session/passkeys</c>. The string form prints no member.</summary>
/// <param name="ChallengeId">The challenge of this session</param>
/// <param name="Name">The owner's own name for the passkey</param>
/// <param name="Credential">The browser's answer in its JSON form</param>
public sealed record PasskeyCreateInput(string? ChallengeId, string? Name, JsonElement Credential = default)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
