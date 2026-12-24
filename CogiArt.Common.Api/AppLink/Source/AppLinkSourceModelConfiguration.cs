// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>Maps the source table: one row per connected app, unique code and token hash.</summary>
internal static class AppLinkSourceModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppLinkClient>(entity =>
        {
            entity.ToTable(AppLinkTables.Client);
            entity.Property(client => client.State).HasConversion<string>().HasMaxLength(AppLinkLimits.StateLength);
            entity.Property(client => client.PairedByRoot).HasDefaultValue(false);
            entity.HasIndex(client => client.CodeHash).IsUnique();
            entity.HasIndex(client => client.TokenHash).IsUnique();
        });
    }
}
