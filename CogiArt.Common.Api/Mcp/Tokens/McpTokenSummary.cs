// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// One token in the list: never the token string, never its hash. The UI shows prefix and suffix (e.g. <c>app_mcp_…X2aB</c>).
/// </summary>
/// <param name="Id">The token's id</param>
/// <param name="Label">The owner's name for it</param>
/// <param name="Prefix">The app's token prefix</param>
/// <param name="DisplaySuffix">The last four characters</param>
/// <param name="Scope">The app-defined scope or null</param>
/// <param name="State">Active, expired or revoked at the moment of the list; always written as the name (<c>"Active"</c>), whatever the
/// app's JSON options say, because the token card reads it as a string</param>
/// <param name="CreatedUtc">When it was created</param>
/// <param name="ExpiresUtc">When it stops (or stopped) working</param>
/// <param name="LastUsedUtc">Its last use, written at most once per interval; null when never used</param>
/// <param name="RevokedUtc">When it was revoked; null when not</param>
/// <param name="CallCount">Its calls in the app's count window (<see cref="IMcpTokenCallCounter"/>); null when the app counts none</param>
/// <param name="IssuedFor">The app it was issued for by a command; null when the owner created it</param>
/// <param name="RenewedUtc">When its secret was last renewed; null when never</param>
public sealed record McpTokenSummary(
    Guid Id,
    string Label,
    string Prefix,
    string DisplaySuffix,
    string? Scope,
    [property: JsonConverter(typeof(JsonStringEnumConverter<McpTokenState>))] McpTokenState State,
    DateTime CreatedUtc,
    DateTime ExpiresUtc,
    DateTime? LastUsedUtc,
    DateTime? RevokedUtc,
    int? CallCount = null,
    string? IssuedFor = null,
    DateTime? RenewedUtc = null);
