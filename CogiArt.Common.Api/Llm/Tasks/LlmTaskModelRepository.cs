// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using CogiArt.Common.Api.Llm.Settings;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CogiArt.Common.Api.Llm.Tasks;

/// <summary>
/// Reads and writes the model chosen per task in the app's database context. A choice is stored with one upsert, so two owners
/// setting the same task at once never collide on the key. A model removed between the caller's check and the write is reported as not
/// stored (the foreign key refuses it), never as an exception.
/// </summary>
/// <param name="context">The app's database context that applied the library's model</param>
public sealed class LlmTaskModelRepository<TContext>(TContext context) : ILlmTaskModelRepository
    where TContext : DbContext
{
    private const string UpsertSql =
        "INSERT INTO " + LlmTables.TaskModel + " (task_key, model_setting_id, updated_utc) VALUES ({0}, {1}, {2}) "
        + "ON CONFLICT (task_key) DO UPDATE SET model_setting_id = EXCLUDED.model_setting_id, updated_utc = EXCLUDED.updated_utc";

    public Task<List<LlmTaskModel>> ListAsync(CancellationToken cancellationToken) =>
        context.Set<LlmTaskModel>().AsNoTracking().OrderBy(task => task.TaskKey).ToListAsync(cancellationToken);

    public Task<LlmModelSetting?> FindModelOfTaskAsync(string taskKey, CancellationToken cancellationToken) =>
        context.Set<LlmTaskModel>()
            .AsNoTracking()
            .Where(task => task.TaskKey == taskKey)
            .Join(context.Set<LlmModelSetting>(), task => task.ModelSettingId, model => model.Id, (_, model) => model)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> UpsertAsync(string taskKey, Guid modelSettingId, DateTime updatedUtc, CancellationToken cancellationToken)
    {
        try
        {
            await context.Database.ExecuteSqlAsync(
                FormattableStringFactory.Create(UpsertSql, taskKey, modelSettingId, updatedUtc), cancellationToken);
            return true;
        }
        catch (Exception exception) when ((exception as PostgresException ?? exception.InnerException as PostgresException)
            is { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return false;
        }
    }

    public async Task RemoveAsync(string taskKey, CancellationToken cancellationToken) =>
        await context.Set<LlmTaskModel>().Where(task => task.TaskKey == taskKey).ExecuteDeleteAsync(cancellationToken);
}