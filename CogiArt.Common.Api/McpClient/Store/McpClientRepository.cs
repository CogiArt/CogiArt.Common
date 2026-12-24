// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// The McpClient store over the app's database context. Adding a connection counts the owner's connections and checks the key under a
/// table lock in one transaction (the caller's when one is open), so two parallel adds cannot pass the
/// limit or take the same key. Writes are not cancellable once begun.
/// Audit rows are an owner's when their connection is the owner's or gone (the area has one owner per installation in practice).
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class McpClientRepository<TContext>(TContext context) : IMcpClientRepository
    where TContext : DbContext
{
    public Task<McpClientConnection?> FindAsync(int ownerId, Guid id, CancellationToken cancellationToken) =>
        context.Set<McpClientConnection>().FirstOrDefaultAsync(row => row.Id == id && row.OwnerId == ownerId, cancellationToken);

    public async Task<IReadOnlyList<McpClientConnection>> ListAsync(int ownerId, CancellationToken cancellationToken) =>
        await context.Set<McpClientConnection>().Where(row => row.OwnerId == ownerId).OrderBy(row => row.Key).ToListAsync(cancellationToken);

    public Task<bool> KnowsSetupConnectionsAsync(CancellationToken cancellationToken) =>
        AppConnectionSchema.HasAsync(context.Set<McpClientConnection>().Select(row => row.RemoteTokenId), cancellationToken);

    public async Task<McpClientAddOutcome> AddAsync(McpClientConnection connection, int maxConnections, params McpClientCall[] audits)
    {
        var none = CancellationToken.None;
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(none)
            : null;
        await context.Database.ExecuteSqlRawAsync(McpClientTables.LockSql, none);
        var owned = context.Set<McpClientConnection>().AsNoTracking().Where(row => row.OwnerId == connection.OwnerId);
        if (await owned.AnyAsync(row => row.Key == connection.Key, none))
        {
            return McpClientAddOutcome.KeyTaken;
        }

        if (await owned.CountAsync(none) >= maxConnections)
        {
            return McpClientAddOutcome.TooManyConnections;
        }

        context.Set<McpClientConnection>().Add(connection);
        context.Set<McpClientCall>().AddRange(audits);
        await context.SaveChangesAsync(none);
        if (transaction is not null)
        {
            await transaction.CommitAsync(none);
        }

        return McpClientAddOutcome.Added;
    }

    public async Task<bool> DeleteAsync(int ownerId, Guid id, McpClientCall audit, McpClientAppRefusal? refusal)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        await context.Database.ExecuteSqlRawAsync(McpClientTables.LockSql, none);
        var deleted = await context.Set<McpClientConnection>().Where(row => row.Id == id && row.OwnerId == ownerId).ExecuteDeleteAsync(none);
        if (deleted == 0)
        {
            return false;
        }

        context.Set<McpClientCall>().Add(audit);
        if (refusal is not null && await FindRefusalAsync(ownerId, refusal.App, none) is null)
        {
            AddRefusal(refusal);
        }

        await context.SaveChangesAsync(none);
        await transaction.CommitAsync(none);
        return true;
    }

    public async Task<IReadOnlyList<McpClientTool>> ToolsAsync(Guid connectionId, CancellationToken cancellationToken) =>
        await context.Set<McpClientTool>().Where(tool => tool.ConnectionId == connectionId).OrderBy(tool => tool.Name).ToListAsync(cancellationToken);

    public Task<McpClientTool?> FindToolAsync(int ownerId, Guid toolId, CancellationToken cancellationToken) =>
        context.Set<McpClientTool>()
            .Where(tool => tool.Id == toolId)
            .Where(tool => context.Set<McpClientConnection>().Any(connection => connection.Id == tool.ConnectionId && connection.OwnerId == ownerId))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<McpClientResolvedTool> ResolveAsync(int ownerId, string key, string toolName, CancellationToken cancellationToken)
    {
        var connection = await context.Set<McpClientConnection>().AsNoTracking()
            .FirstOrDefaultAsync(row => row.OwnerId == ownerId && row.Key == key, cancellationToken);
        var tool = connection is null
            ? null
            : await context.Set<McpClientTool>().AsNoTracking()
                .FirstOrDefaultAsync(row => row.ConnectionId == connection.Id && row.Name == toolName, cancellationToken);
        return new McpClientResolvedTool(connection, tool);
    }

    public async Task<McpClientResolvedTool> ResolveAsync(int ownerId, Guid toolId, CancellationToken cancellationToken)
    {
        var tool = await context.Set<McpClientTool>().AsNoTracking().FirstOrDefaultAsync(row => row.Id == toolId, cancellationToken);
        var connection = tool is null
            ? null
            : await context.Set<McpClientConnection>().AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == tool.ConnectionId && row.OwnerId == ownerId, cancellationToken);
        return connection is null ? new McpClientResolvedTool(null, null) : new McpClientResolvedTool(connection, tool);
    }

    public async Task<IReadOnlyList<string>> ProtectedTokensAsync(int ownerId, CancellationToken cancellationToken) =>
        (await context.Set<McpClientConnection>().AsNoTracking().Where(row => row.OwnerId == ownerId)
            .Select(row => new { row.TokenProtected, row.PreviousTokenProtected }).ToListAsync(cancellationToken))
        .SelectMany(row => new[] { row.TokenProtected, row.PreviousTokenProtected }).OfType<string>().ToList();

    public Task<McpClientAppRefusal?> FindRefusalAsync(int ownerId, string app, CancellationToken cancellationToken) =>
        context.Set<McpClientAppRefusal>().FirstOrDefaultAsync(refusal => refusal.OwnerId == ownerId && refusal.App == app, cancellationToken);

    public void AddRefusal(McpClientAppRefusal refusal) => context.Set<McpClientAppRefusal>().Add(refusal);

    public void RemoveRefusal(McpClientAppRefusal refusal) => context.Set<McpClientAppRefusal>().Remove(refusal);

    public void AddTool(McpClientTool tool) => context.Set<McpClientTool>().Add(tool);

    public void AddAudit(McpClientCall audit) => context.Set<McpClientCall>().Add(audit);

    public Task SaveAsync() => context.SaveChangesAsync(CancellationToken.None);

    public async Task DiscardAsync(McpClientConnection connection)
    {
        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            var mine = entry.Entity switch
            {
                McpClientTool tool => tool.ConnectionId == connection.Id,
                McpClientCall => entry.State == EntityState.Added,
                _ => false,
            };
            if (!mine)
            {
                continue;
            }

            if (entry.State == EntityState.Added)
            {
                entry.State = EntityState.Detached;
            }
            else
            {
                await entry.ReloadAsync();
            }
        }

        await context.Entry(connection).ReloadAsync();
    }

    public async Task<IReadOnlyList<McpClientCall>> AuditAsync(
        int ownerId, Guid? connectionId, int page, int pageSize, CancellationToken cancellationToken) =>
        await Owned(ownerId, connectionId).OrderByDescending(row => row.OccurredUtc).ThenByDescending(row => row.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

    public Task<int> CountAuditAsync(int ownerId, Guid? connectionId, CancellationToken cancellationToken) =>
        Owned(ownerId, connectionId).CountAsync(cancellationToken);

    public Task<int> DeleteAuditBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.Set<McpClientCall>().Where(row => row.OccurredUtc < cutoffUtc).ExecuteDeleteAsync(cancellationToken);

    public override string ToString() => nameof(McpClientRepository<TContext>);

    private IQueryable<McpClientCall> Owned(int ownerId, Guid? connectionId) =>
        context.Set<McpClientCall>().AsNoTracking()
            .Where(row => row.OwnerId == ownerId)
            .Where(row => connectionId == null || row.ConnectionId == connectionId);
}
