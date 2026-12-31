// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// Stores the sign-in log. An added row is detached after the write, also when the write fails, so a failed log write never rides along
/// with a later save of the same scope. The list is the newest first (ties by id, so pages do not overlap).
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class SignInEventRepository<TContext>(TContext context) : ISignInEventRepository
    where TContext : DbContext
{
    public async Task AddAsync(SignInEvent entry)
    {
        context.Set<SignInEvent>().Add(entry);
        try
        {
            await context.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            context.Entry(entry).State = EntityState.Detached;
        }
    }

    public async Task<SignInEventPage> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var total = await context.Set<SignInEvent>().CountAsync(cancellationToken);
        var items = await context.Set<SignInEvent>().AsNoTracking()
            .OrderByDescending(entry => entry.OccurredUtc)
            .ThenByDescending(entry => entry.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new SignInEventPage(items, total, page, pageSize);
    }

    public async Task<IReadOnlyList<SignInEvent>> ListImportantAsync(int count, CancellationToken cancellationToken) =>
        await context.Set<SignInEvent>().AsNoTracking()
            .Where(SignInEventImportance.Matters)
            .OrderByDescending(entry => entry.OccurredUtc)
            .ThenByDescending(entry => entry.Id)
            .Take(count)
            .ToListAsync(cancellationToken);

    public async Task<bool> HasRecentResetAsync(int successesAfter, CancellationToken cancellationToken)
    {
        var reset = await context.Set<SignInEvent>()
            .Where(entry => entry.Kind == SignInEventKind.SignInReset)
            .MaxAsync(entry => (DateTime?)entry.OccurredUtc, cancellationToken);
        return reset is not null
            && await context.Set<SignInEvent>().CountAsync(
                entry => entry.OccurredUtc > reset && entry.Outcome == SignInEventOutcome.Succeeded, cancellationToken) < successesAfter;
    }

    public Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.Set<SignInEvent>().Where(entry => entry.OccurredUtc < cutoffUtc).ExecuteDeleteAsync(cancellationToken);
}