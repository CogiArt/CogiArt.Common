// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The answer to a token creation: the only time the token string leaves the server. The string form never shows the token.
/// </summary>
/// <param name="Id">The token's id</param>
/// <param name="Label">The owner's name for it</param>
/// <param name="Prefix">The app's token prefix</param>
/// <param name="DisplaySuffix">The last four characters</param>
/// <param name="Scope">The app-defined scope or null</param>
/// <param name="CreatedUtc">When it was created</param>
/// <param name="ExpiresUtc">When it stops working</param>
/// <param name="Token">The token string, shown once</param>
public sealed record McpTokenCreated(
    Guid Id, string Label, string Prefix, string DisplaySuffix, string? Scope, DateTime CreatedUtc, DateTime ExpiresUtc, string Token)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(" = ").Append(Id);
        return true;
    }
}
