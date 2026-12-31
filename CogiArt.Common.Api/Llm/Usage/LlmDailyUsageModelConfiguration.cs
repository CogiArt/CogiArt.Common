// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Llm.Usage;

/// <summary>Maps the daily count to its table, one row per date.</summary>
internal static class LlmDailyUsageModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<LlmDailyUsage>(entity =>
        {
            entity.ToTable(LlmTables.DailyUsage);
            entity.HasKey(usage => usage.Day);
            entity.Property(usage => usage.Day).ValueGeneratedNever();
        });
}
