// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The answer to issuing or renewing a token for another app. The string form never shows the secret.
/// </summary>
/// <param name="Outcome">What became of it</param>
/// <param name="Secret">Id, expiry and secret; only with <see cref="McpAppTokenOutcome.Done"/></param>
public sealed record McpAppTokenResult(McpAppTokenOutcome Outcome, McpTokenRenewal? Secret = null);
