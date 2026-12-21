// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Audit;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// The McpClient audit key row in the app's database context. Adding is safe against a second instance adding at the same moment (the
/// primary key decides, the loser reads the winner's key).
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class McpClientAuditKeyStore<TContext>(TContext context) : IKcAuditKeyStore
    where TContext : DbContext
{
    private const string InsertSql =
        "INSERT INTO mcp_client_audit_key (id, protected_key, created_utc) VALUES ({0}, {1}, {2}) ON CONFLICT (id) DO NOTHING";

    public Task<string?> FindAsync() =>
        context.Set<McpClientAuditKey>().AsNoTracking().Where(key => key.Id == McpClientAuditKey.SingleId).Select(key => key.ProtectedKey)
            .FirstOrDefaultAsync(CancellationToken.None);

    public async Task<string> AddOrGetAsync(string protectedKey, DateTime createdUtc)
    {
        await context.Database.ExecuteSqlRawAsync(InsertSql, [McpClientAuditKey.SingleId, protectedKey, createdUtc], CancellationToken.None);
        return await FindAsync() ?? protectedKey;
    }

    public Task ReplaceAsync(string protectedKey, DateTime createdUtc) =>
        context.Set<McpClientAuditKey>().Where(stored => stored.Id == McpClientAuditKey.SingleId).ExecuteUpdateAsync(
            setters => setters.SetProperty(stored => stored.ProtectedKey, protectedKey).SetProperty(stored => stored.CreatedUtc, createdUtc),
            CancellationToken.None);

    public override string ToString() => nameof(McpClientAuditKeyStore<TContext>);
}
