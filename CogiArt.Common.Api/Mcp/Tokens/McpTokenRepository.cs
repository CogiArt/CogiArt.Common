// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The MCP tokens in the app's database context. Adding counts the owner's active tokens and inserts under a table lock in one
/// transaction, so parallel creations never pass the limit. The lookup reads by the unique hash index, active tokens only.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class McpTokenRepository<TContext>(TContext context) : IMcpTokenRepository
    where TContext : DbContext
{
    public async Task<bool> AddWithinLimitAsync(McpAccessToken token, int maxActive, DateTime nowUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(McpTables.LockSql, cancellationToken);
        var ownerId = token.OwnerId;
        var active = await Tokens().Where(McpAccessToken.ActiveAt(nowUtc)).CountAsync(stored => stored.OwnerId == ownerId, cancellationToken);
        if (active >= maxActive)
        {
            return false;
        }

        context.Set<McpAccessToken>().Add(token);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        context.Entry(token).State = EntityState.Detached;
        return true;
    }

    public Task<McpAccessToken?> FindActiveByHashAsync(string tokenHash, DateTime nowUtc, CancellationToken cancellationToken) =>
        Tokens().Where(McpAccessToken.ActiveAt(nowUtc)).FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken) =>
        Tokens().Where(McpAccessToken.ActiveAt(nowUtc)).AnyAsync(token => token.Id == id, cancellationToken);

    public Task TouchLastUsedAsync(Guid id, DateTime usedUtc, DateTime touchedBeforeUtc, CancellationToken cancellationToken) =>
        context.Set<McpAccessToken>()
            .Where(token => token.Id == id && (token.LastUsedUtc == null || token.LastUsedUtc < touchedBeforeUtc))
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.LastUsedUtc, usedUtc), cancellationToken);

    public async Task<IReadOnlyList<McpAccessToken>> ListAsync(
        Expression<Func<McpAccessToken, bool>> visible, int limit, CancellationToken cancellationToken) =>
        await Tokens().Where(visible).OrderByDescending(token => token.CreatedUtc).ThenBy(token => token.Id).Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<bool> RevokeAsync(
        Guid id, Expression<Func<McpAccessToken, bool>> visible, DateTime revokedUtc, CancellationToken cancellationToken)
    {
        var changed = await context.Set<McpAccessToken>().Where(visible)
            .Where(token => token.Id == id && token.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedUtc, revokedUtc), cancellationToken);
        return changed == 1 || await Tokens().Where(visible).AnyAsync(token => token.Id == id, cancellationToken);
    }

    public Task<int> RevokeAllForOwnerAsync(int ownerId, DateTime revokedUtc, CancellationToken cancellationToken) =>
        context.Set<McpAccessToken>()
            .Where(token => token.OwnerId == ownerId && token.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedUtc, revokedUtc), cancellationToken);

    public Task<int> DeleteEndedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.Set<McpAccessToken>()
            .Where(token => (token.RevokedUtc != null && token.RevokedUtc < cutoffUtc) || token.ExpiresUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);

    private IQueryable<McpAccessToken> Tokens() => context.Set<McpAccessToken>().AsNoTracking();
}
