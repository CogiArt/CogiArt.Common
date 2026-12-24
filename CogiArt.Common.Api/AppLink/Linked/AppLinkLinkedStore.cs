// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The linked side's rows in the app's database context.</summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class AppLinkLinkedStore<TContext>(TContext context) : IAppLinkLinkedStore
    where TContext : DbContext
{
    public Task<AppLinkSource?> ReadAsync(CancellationToken cancellationToken) =>
        context.Set<AppLinkSource>().AsNoTracking().FirstOrDefaultAsync(cancellationToken);

    public Task<AppLinkSource?> OpenAsync(CancellationToken cancellationToken)
    {
        context.ChangeTracker.Clear();
        return context.Set<AppLinkSource>().FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> HasPendingMigrationsAsync(CancellationToken cancellationToken) =>
        (await context.Database.GetPendingMigrationsAsync(cancellationToken)).Any();

    public Task<bool> KnowsAttestationAsync(CancellationToken cancellationToken) =>
        AppConnectionSchema.HasAsync(context.Set<AppLinkSource>().Select(source => source.SameServerLinkId), cancellationToken);

    public async Task<AppLinkLocalSettings> LoadAsync(bool tracked, CancellationToken cancellationToken)
    {
        IQueryable<LlmProviderSetting> providers = context.Set<LlmProviderSetting>();
        IQueryable<LlmModelSetting> models = context.Set<LlmModelSetting>();
        if (!tracked)
        {
            providers = providers.AsNoTracking();
            models = models.AsNoTracking();
        }

        return new AppLinkLocalSettings(await providers.ToListAsync(cancellationToken), await models.ToListAsync(cancellationToken));
    }

    public void Add(AppLinkSource source) => context.Set<AppLinkSource>().Add(source);

    public void Add(IEnumerable<LlmProviderSetting> providers, IEnumerable<LlmModelSetting> models)
    {
        context.Set<LlmProviderSetting>().AddRange(providers);
        context.Set<LlmModelSetting>().AddRange(models);
    }

    public void Remove(AppLinkSource source) => context.Set<AppLinkSource>().Remove(source);

    public void Remove(IEnumerable<LlmProviderSetting> providers, IEnumerable<LlmModelSetting> models)
    {
        context.Set<LlmModelSetting>().RemoveRange(models);
        context.Set<LlmProviderSetting>().RemoveRange(providers);
    }

    public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        context.Database.BeginTransactionAsync(cancellationToken);

    public async Task SaveWithoutSharedAsync(CancellationToken cancellationToken)
    {
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await context.SaveChangesAsync(cancellationToken);
        await context.Set<AppLinkSharedSection>().Where(row => !AppLinkLocalSections.All.Contains(row.Section))
            .ExecuteDeleteAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    public async Task SaveWithDefaultAsync(LlmModelSetting newDefault, CancellationToken cancellationToken)
    {
        await using var transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        foreach (var old in context.ChangeTracker.Entries<LlmModelSetting>().Select(entry => entry.Entity).Where(model => model.IsDefault))
        {
            old.IsDefault = false;
        }

        await context.SaveChangesAsync(cancellationToken);
        newDefault.IsDefault = true;
        await context.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
