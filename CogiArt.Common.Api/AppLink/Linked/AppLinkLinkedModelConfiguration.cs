// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>Maps the linked app's table with its single row.</summary>
internal static class AppLinkLinkedModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppLinkSharedSection>(entity =>
        {
            entity.ToTable(AppLinkTables.SharedSection);
            entity.HasKey(section => section.Section);
            entity.Property(section => section.State).HasConversion<string>().HasMaxLength(AppLinkLimits.StateLength);
        });
        ApplyLink(modelBuilder);
    }

    internal static void ApplyLink(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppLinkSource>(entity =>
        {
            entity.ToTable(AppLinkTables.Source);
            entity.Property(source => source.Id).ValueGeneratedNever();
            // Root's pairing writes the row beside the running service: a save that read another link writes nothing.
            entity.Property(source => source.LinkId).IsConcurrencyToken();
            entity.Property(source => source.State).HasConversion<string>().HasMaxLength(AppLinkLimits.StateLength);
            entity.Property(source => source.Problem).HasConversion<string>().HasMaxLength(AppLinkLimits.StateLength);
        });
    }
}
