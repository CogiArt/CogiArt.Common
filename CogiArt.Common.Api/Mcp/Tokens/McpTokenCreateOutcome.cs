// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// What became of a token creation.
/// </summary>
public enum McpTokenCreateOutcome
{
    Created = 0,
    InvalidLabel = 1,
    InvalidScope = 2,
    TooManyTokens = 3,
    ConfirmationMissing = 4,
}
