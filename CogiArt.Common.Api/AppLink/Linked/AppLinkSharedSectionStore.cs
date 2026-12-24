// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Sections;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>Keeps the shared sections in the app's database and hands their content to the services they lie over.</summary>
/// <param name="context">The app's database context</param>
public sealed class AppLinkSharedSectionStore<TContext>(TContext context) : IAppLinkSharedSectionStore, IAppLinkSharedContent
    where TContext : DbContext
{
    // An advisory lock and not a row lock, because the first change finds no row to lock.
    private const string LockSectionSql = "SELECT pg_advisory_xact_lock(hashtextextended('app_link_shared_section:' || {0}, 0))";

    public async Task<IReadOnlyList<AppLinkSharedSection>> ListAsync(CancellationToken cancellationToken) =>
        await context.Set<AppLinkSharedSection>()
            .Select(row => new AppLinkSharedSection { Section = row.Section, State = row.State, Tag = row.Tag })
            .ToListAsync(cancellationToken);

    public async Task<byte[]?> ReadAsync(string section, CancellationToken cancellationToken) =>
        await context.Set<AppLinkSharedSection>().AsNoTracking()
            .Where(row => row.Section == section && row.State == AppLinkSharedSectionState.Held
                && context.Set<AppLinkSource>().Any(source => source.State == AppLinkLinkState.Active))
            .Select(row => row.Content)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task SaveAsync(AppLinkSharedSection section, CancellationToken cancellationToken)
    {
        // Delete and insert, both or neither: without the row a resting provider or a withdrawn consent would be forgotten.
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await RemoveAsync(section.Section, cancellationToken);
        var entry = context.Set<AppLinkSharedSection>().Add(section);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    public async Task ChangeLocalAsync(string section, Func<byte[]?, byte[]?> change, CancellationToken cancellationToken)
    {
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await context.Database.ExecuteSqlRawAsync(LockSectionSql, [section], cancellationToken);
        if (change(await ReadLocalAsync(section, cancellationToken)) is { } content)
        {
            await SaveAsync(
                new AppLinkSharedSection { Section = section, State = AppLinkSharedSectionState.Held, Content = content },
                cancellationToken);
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    public Task RemoveAsync(string section, CancellationToken cancellationToken) =>
        context.Set<AppLinkSharedSection>().Where(row => row.Section == section).ExecuteDeleteAsync(cancellationToken);

    public Task ClearAsync(CancellationToken cancellationToken) =>
        context.Set<AppLinkSharedSection>().Where(row => !AppLinkLocalSections.All.Contains(row.Section))
            .ExecuteDeleteAsync(cancellationToken);

    public async Task<byte[]?> ReadLocalAsync(string section, CancellationToken cancellationToken) =>
        await context.Set<AppLinkSharedSection>().AsNoTracking()
            .Where(row => row.Section == section && row.State == AppLinkSharedSectionState.Held)
            .Select(row => row.Content)
            .FirstOrDefaultAsync(cancellationToken);
}
