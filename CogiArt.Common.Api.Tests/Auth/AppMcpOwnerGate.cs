// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>An MCP owner gate of the app's own.</summary>
internal sealed class AppMcpOwnerGate : IMcpOwnerGate
{
    public Task<bool> IsOwnerActiveAsync(int ownerId, CancellationToken cancellationToken) => Task.FromResult(true);
}
