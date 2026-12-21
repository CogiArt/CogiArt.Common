// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The default visibility: a caller sees and revokes only the tokens it created.
/// </summary>
/// <param name="owner">The current owner</param>
public sealed class OwnMcpTokenVisibility(ICurrentOwnerId owner) : IMcpTokenVisibility
{
    public Expression<Func<McpAccessToken, bool>> Visible()
    {
        var ownerId = owner.Value;
        return token => token.OwnerId == ownerId;
    }
}
