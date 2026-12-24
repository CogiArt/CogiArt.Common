// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The state of the token issued for another app, without any secret.
/// </summary>
/// <param name="Id">The token's id</param>
/// <param name="State">Active, expired or revoked</param>
/// <param name="DisplaySuffix">The last four characters of its current secret</param>
/// <param name="ExpiresUtc">When it ends (or ended)</param>
/// <param name="LastUsedUtc">Its last use; null when its current secret was never used</param>
/// <param name="RenewedUtc">When its secret was last renewed; null when never</param>
public sealed record McpAppTokenStatus(Guid Id, McpTokenState State, string DisplaySuffix, DateTime ExpiresUtc, DateTime? LastUsedUtc,
    DateTime? RenewedUtc);
