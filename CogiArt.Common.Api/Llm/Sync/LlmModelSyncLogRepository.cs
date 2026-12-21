// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Llm.Sync;

/// <summary>
/// Stores the model update log. An add commits the new rows and then removes, in one statement, every row that is not among the
/// newest ones to keep (ordered by sync time, then id).
/// </summary>
/// <param name="context">The app's database context that applied the library's model</param>
public sealed class LlmModelSyncLogRepository<TContext>(TContext context) : ILlmModelSyncLogRepository
    where TContext : DbContext
{
    public async Task AddAsync(IReadOnlyCollection<LlmModelSyncLog> logs, int keepNewest, CancellationToken cancellationToken)
    {
        if (logs.Count > 0)
        {
            context.Set<LlmModelSyncLog>().AddRange(logs);
            await context.SaveChangesAsync(cancellationToken);
        }

        var kept = context.Set<LlmModelSyncLog>()
            .OrderByDescending(log => log.SyncedUtc)
            .ThenByDescending(log => log.Id)
            .Take(keepNewest)
            .Select(log => log.Id);
        await context.Set<LlmModelSyncLog>().Where(log => !kept.Contains(log.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    public Task<List<LlmModelSyncLog>> ListNewestAsync(int limit, CancellationToken cancellationToken) =>
        context.Set<LlmModelSyncLog>().AsNoTracking()
            .OrderByDescending(log => log.SyncedUtc)
            .ThenByDescending(log => log.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
}
