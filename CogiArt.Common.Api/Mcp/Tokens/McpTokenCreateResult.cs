// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The outcome of a token creation and, when created, the token.
/// </summary>
/// <param name="Outcome">What became of the creation</param>
/// <param name="Token">The created token; null unless <paramref name="Outcome"/> is <see cref="McpTokenCreateOutcome.Created"/></param>
public sealed record McpTokenCreateResult(McpTokenCreateOutcome Outcome, McpTokenCreated? Token);
