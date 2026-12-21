// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Auth;

/// <summary>
/// Who calls the MCP route: the token, the owner who created it and its app-defined scope. A tool reads it with
/// <see cref="McpCallerReader.Read"/> and filters what it shows by owner and scope.
/// </summary>
/// <param name="TokenId">The id of the signed-in token</param>
/// <param name="OwnerId">The owner who created it</param>
/// <param name="Scope">The app-defined scope; null when the app declares none</param>
public sealed record McpCaller(Guid TokenId, int OwnerId, string? Scope);
