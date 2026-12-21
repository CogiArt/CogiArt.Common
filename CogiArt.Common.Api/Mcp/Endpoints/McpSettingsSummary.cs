// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Endpoints;

/// <summary>
/// What the token card needs to explain the connection: the MCP route, the server name, the token prefix, the scopes with their default,
/// the lifetime of a token, the active limit, the scopes that need a confirmation and the window of the call count. No secret.
/// </summary>
/// <param name="Route">The MCP route, e.g. <c>/mcp</c></param>
/// <param name="ServerName">The server name the MCP route reports</param>
/// <param name="TokenPrefix">The prefix every token starts with</param>
/// <param name="Scopes">The app-defined scopes; empty when the app declares none</param>
/// <param name="DefaultScope">The scope a token gets when none is chosen</param>
/// <param name="TokenLifetimeDays">Days until a new token expires</param>
/// <param name="MaxActiveTokensPerOwner">Active tokens an owner may have</param>
/// <param name="ConfirmScopes">The scopes that need the owner's explicit confirmation; empty when none</param>
/// <param name="CallCountWindowDays">The days of the token list's call count; null when the app counts no calls</param>
public sealed record McpSettingsSummary(
    string Route,
    string ServerName,
    string TokenPrefix,
    IReadOnlyList<string> Scopes,
    string? DefaultScope,
    int TokenLifetimeDays,
    int MaxActiveTokensPerOwner,
    IReadOnlyList<string>? ConfirmScopes = null,
    int? CallCountWindowDays = null);
