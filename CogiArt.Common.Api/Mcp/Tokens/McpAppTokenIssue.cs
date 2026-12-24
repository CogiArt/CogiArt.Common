// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// What the store did with a token to issue for another app.
/// </summary>
/// <param name="Outcome">What became of it</param>
/// <param name="TokenId">The row that carries the secret now: a new one, or the expired one that was filled anew</param>
public sealed record McpAppTokenIssue(McpAppTokenOutcome Outcome, Guid? TokenId = null);
