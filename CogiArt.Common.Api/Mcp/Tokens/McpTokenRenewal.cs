// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// A renewed secret of an existing token: the only time it leaves the server. The string form never shows it.
/// </summary>
/// <param name="Id">The token's id, the same as before</param>
/// <param name="DisplaySuffix">The last four characters of the renewed secret</param>
/// <param name="ExpiresUtc">When the token ends once the renewed secret was used</param>
/// <param name="Token">The renewed token string</param>
public sealed record McpTokenRenewal(Guid Id, string DisplaySuffix, DateTime ExpiresUtc, string Token)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Id)).Append(" = ").Append(Id);
        return true;
    }
}
