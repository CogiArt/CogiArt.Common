// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.Mcp;

/// <summary>
/// The MCP owner gate of the Auth area (the default when both areas are on and the app registered no gate of its own): a token works only
/// while the single owner row exists, so a token of a reset owner stops at its next call (the reset also deletes the tokens).
/// </summary>
/// <param name="context">The app's database context</param>
public sealed class AuthMcpOwnerGate<TContext>(TContext context) : IMcpOwnerGate
    where TContext : DbContext
{
    public async Task<bool> IsOwnerActiveAsync(int ownerId, CancellationToken cancellationToken) =>
        ownerId == SingleOwnerId.OwnerId && await context.Set<OwnerAccount>().AnyAsync(owner => owner.Id == ownerId, cancellationToken);
}