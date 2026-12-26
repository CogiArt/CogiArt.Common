// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>A challenge for the browser. The string form prints no member.</summary>
/// <param name="ChallengeId">Named again with the answer</param>
/// <param name="Options">The options in the JSON form of the browser</param>
/// <param name="ExpiresUtc">The end of the challenge</param>
public sealed record PasskeyChallengeResponse(string ChallengeId, JsonElement Options, DateTime ExpiresUtc)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
