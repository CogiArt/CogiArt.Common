// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// Stores LLM providers and models. Every add and the default switch commit immediately; the default switch
/// clears the old default before it sets the new one, inside one transaction, because the partial unique index
/// on <c>is_default</c> allows only one default at any moment. An unknown model id rolls the transaction back, so the
/// old default stays. Removing a provider first locks its row (<c>FOR UPDATE</c>), so a model insert for it, which needs a key-share
/// lock on that row for the foreign key <c>llm_model_setting.provider_id</c>, waits until the removal ends and then fails; no model can
/// appear between the delete of its models and the default check. It then deletes its models that are not the default and the provider
/// in one transaction; a default model of it (also one a parallel default switch committed first) rolls everything back. A default
/// switch that runs at the same moment waits for the row lock and then finds its model gone, so it changes nothing. An add of a model
/// whose provider does not exist (any more) stores nothing and returns false, like a taken model id.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class LlmSettingsRepository<TContext>(TContext context) : ILlmSettingsRepository
    where TContext : DbContext
{
    private const string LockProviderSql =
        "SELECT 1 AS \"Value\" FROM " + LlmTables.ProviderSetting + " WHERE provider_id = {0} FOR UPDATE";

    public Task<List<LlmProviderSetting>> ListProvidersAsync(CancellationToken cancellationToken) =>
        context.Set<LlmProviderSetting>().AsNoTracking()
            .OrderBy(provider => provider.Priority)
            .ThenBy(provider => provider.ProviderId)
            .ToListAsync(cancellationToken);

    public Task<LlmProviderSetting?> FindProviderAsync(string providerId, CancellationToken cancellationToken) =>
        context.Set<LlmProviderSetting>().FirstOrDefaultAsync(provider => provider.ProviderId == providerId, cancellationToken);

    public Task<LlmProviderSetting?> ReadProviderAsync(string providerId, CancellationToken cancellationToken) =>
        context.Set<LlmProviderSetting>().AsNoTracking().FirstOrDefaultAsync(provider => provider.ProviderId == providerId, cancellationToken);

    public async Task AddProvidersAsync(IReadOnlyCollection<LlmProviderSetting> providers, CancellationToken cancellationToken)
    {
        context.Set<LlmProviderSetting>().AddRange(providers);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TryAddProviderAsync(LlmProviderSetting provider, CancellationToken cancellationToken)
    {
        var lowerId = provider.ProviderId.ToLowerInvariant();
        if (await context.Set<LlmProviderSetting>().AnyAsync(existing => existing.ProviderId.ToLower() == lowerId, cancellationToken))
        {
            return false;
        }

        var entry = context.Set<LlmProviderSetting>().Add(provider);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }

    public Task<List<LlmModelSetting>> ListModelsAsync(CancellationToken cancellationToken) =>
        context.Set<LlmModelSetting>().AsNoTracking()
            .OrderBy(model => model.ModelName)
            .ThenBy(model => model.ModelId)
            .ToListAsync(cancellationToken);

    public Task<LlmModelSetting?> FindModelAsync(string modelId, CancellationToken cancellationToken) =>
        context.Set<LlmModelSetting>().FirstOrDefaultAsync(model => model.ModelId == modelId, cancellationToken);

    public async Task AddModelAsync(LlmModelSetting model, CancellationToken cancellationToken)
    {
        context.Set<LlmModelSetting>().Add(model);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<LlmModelSetting?> FindDefaultModelAsync(CancellationToken cancellationToken) =>
        context.Set<LlmModelSetting>().AsNoTracking().FirstOrDefaultAsync(model => model.IsDefault, cancellationToken);

    public async Task<bool> TryAddModelAsync(LlmModelSetting model, CancellationToken cancellationToken)
    {
        var entry = context.Set<LlmModelSetting>().Add(model);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation })
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }

    public async Task<bool> EnableModelAsync(string modelId, CancellationToken cancellationToken) =>
        await context.Set<LlmModelSetting>()
            .Where(model => model.ModelId == modelId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(model => model.IsEnabled, true), cancellationToken) == 1;

    public async Task<bool> DisableNonDefaultModelAsync(string modelId, CancellationToken cancellationToken) =>
        await context.Set<LlmModelSetting>()
            .Where(model => model.ModelId == modelId && !model.IsDefault)
            .ExecuteUpdateAsync(setters => setters.SetProperty(model => model.IsEnabled, false), cancellationToken) == 1;

    public async Task<bool> SetModelEnabledByOwnerAsync(string modelId, bool isEnabled, CancellationToken cancellationToken) =>
        await context.Set<LlmModelSetting>()
            .Where(model => model.ModelId == modelId && (isEnabled || !model.IsDefault))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(model => model.IsEnabled, isEnabled).SetProperty(model => model.AddedBySync, false),
                cancellationToken) == 1;

    public async Task<bool> SetDefaultModelAsync(string modelId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Set<LlmModelSetting>()
            .Where(model => model.IsDefault && model.ModelId != modelId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(model => model.IsDefault, false), cancellationToken);
        var updatedRows = await context.Set<LlmModelSetting>()
            .Where(model => model.ModelId == modelId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(model => model.IsDefault, true), cancellationToken);
        if (updatedRows == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SetDefaultModelIfNoneAsync(string modelId, CancellationToken cancellationToken)
    {
        try
        {
            return await context.Set<LlmModelSetting>()
                .Where(model => model.ModelId == modelId && model.IsEnabled && !context.Set<LlmModelSetting>().Any(other => other.IsDefault))
                .ExecuteUpdateAsync(setters => setters.SetProperty(model => model.IsDefault, true), cancellationToken) == 1;
        }
        catch (Exception exception) when ((exception as PostgresException ?? exception.InnerException as PostgresException)
            is { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    public async Task<bool> RemoveNonDefaultModelAsync(string modelId, CancellationToken cancellationToken) =>
        await context.Set<LlmModelSetting>().Where(model => model.ModelId == modelId && !model.IsDefault).ExecuteDeleteAsync(cancellationToken) == 1;

    public async Task<DeleteLlmProviderResult> RemoveProviderAsync(string providerId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var lockedRows = await context.Database
            .SqlQuery<int>(FormattableStringFactory.Create(LockProviderSql, providerId))
            .ToListAsync(cancellationToken);
        if (lockedRows.Count == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return DeleteLlmProviderResult.UnknownProvider;
        }

        await context.Set<LlmModelSetting>()
            .Where(model => model.ProviderId == providerId && !model.IsDefault)
            .ExecuteDeleteAsync(cancellationToken);
        if (await context.Set<LlmModelSetting>().AnyAsync(model => model.ProviderId == providerId, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return DeleteLlmProviderResult.HoldsDefaultModel;
        }

        await context.Set<LlmProviderSetting>()
            .Where(provider => provider.ProviderId == providerId)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return DeleteLlmProviderResult.Deleted;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
