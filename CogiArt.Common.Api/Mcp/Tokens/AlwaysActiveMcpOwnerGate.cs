// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The default owner gate: every owner is active (an app with one owner, or one that revokes a disabled user's tokens itself).
/// </summary>
public sealed class AlwaysActiveMcpOwnerGate : IMcpOwnerGate
{
    public Task<bool> IsOwnerActiveAsync(int ownerId, CancellationToken cancellationToken) => Task.FromResult(true);
}
