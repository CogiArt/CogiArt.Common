// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The app's answer whether the owner of an MCP token may still use it (scoped; it gets only the owner id, because it is also asked
/// from a job's own scope without a request). Asked at every sign-in on the MCP route and by <c>McpJobContext.IsTokenActiveAsync</c>:
/// a token of an owner who is not active signs in nothing and a job of that owner persists nothing. Default
/// (<see cref="AlwaysActiveMcpOwnerGate"/>): every owner is active. An app that can disable or delete a user must register its own
/// gate before <c>AddCogiArtCommon</c> and/or call <c>McpTokenService.RevokeAllForOwnerAsync</c> when it disables the user; otherwise
/// that user's tokens keep working until they expire (up to <c>TokenLifetimeDays</c>).
/// </summary>
public interface IMcpOwnerGate
{
    /// <param name="ownerId">The owner who created the token</param>
    /// <param name="cancellationToken">Ends the check early</param>
    Task<bool> IsOwnerActiveAsync(int ownerId, CancellationToken cancellationToken);
}
