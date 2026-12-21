// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The app's rule which tokens the current caller sees and may revoke (scoped, so it may read the signed-in user). The library applies it
/// to the list and to every revocation: a token outside it is not listed and cannot be revoked. Default: the caller's own tokens
/// (<see cref="OwnMcpTokenVisibility"/>). An app where an administrator manages every token returns a wider filter for that user.
/// </summary>
public interface IMcpTokenVisibility
{
    /// <summary>The filter of the visible tokens; it must translate to SQL.</summary>
    Expression<Func<McpAccessToken, bool>> Visible();
}
