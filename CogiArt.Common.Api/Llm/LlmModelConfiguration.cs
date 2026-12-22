// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Tasks;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// Maps the providers, models, sync log and task models to their tables. The first three are mapped exactly like the apps' existing
/// schema (alternate key on the provider id, cascade from the provider to its models, at most one default model, test results as
/// JSON) and declare no default values; <c>llm_task_model</c> cascades from its model.
/// </summary>
internal static class LlmModelConfiguration
{
    private const string PostgresRowVersionColumn = "xmin";
    private const string PostgresRowVersionType = "xid";

    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LlmProviderSetting>(entity =>
        {
            entity.ToTable(LlmTables.ProviderSetting);
            entity.Property(provider => provider.RowVersion)
                .HasColumnName(PostgresRowVersionColumn)
                .HasColumnType(PostgresRowVersionType)
                .IsRowVersion();
            entity.HasIndex(provider => provider.ProviderId).IsUnique();
        });

        modelBuilder.Entity<LlmModelSetting>(entity =>
        {
            entity.ToTable(LlmTables.ModelSetting);
            entity.HasIndex(model => model.ModelId).IsUnique();
            entity.HasIndex(model => model.IsDefault).IsUnique().HasFilter(LlmTables.SingleDefaultFilter);
            entity.HasOne<LlmProviderSetting>()
                .WithMany()
                .HasForeignKey(model => model.ProviderId)
                .HasPrincipalKey(provider => provider.ProviderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LlmModelSyncLog>(entity =>
        {
            entity.ToTable(LlmTables.ModelSyncLog);
            entity.HasIndex(log => log.SyncedUtc);
            entity.OwnsMany(log => log.ModelTestResults, results => results.ToJson(LlmTables.ModelTestResultsColumn));
        });

        modelBuilder.Entity<LlmTaskModel>(entity =>
        {
            entity.ToTable(LlmTables.TaskModel);
            entity.HasKey(task => task.TaskKey);
            entity.Property(task => task.TaskKey).ValueGeneratedNever();
            entity.HasOne<LlmModelSetting>()
                .WithMany()
                .HasForeignKey(task => task.ModelSettingId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}