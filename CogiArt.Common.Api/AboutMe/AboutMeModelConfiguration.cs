// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>Maps <see cref="OwnerAboutMe"/> to <c>owner_about_me</c>.</summary>
internal static class AboutMeModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<OwnerAboutMe>(entity =>
        {
            entity.ToTable(AboutMeTables.AboutMe);
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).HasMaxLength(AboutMeTables.IdLength);
            entity.Property(row => row.Kind).HasMaxLength(AboutMeTables.KindLength);
            entity.Property(row => row.Value).HasMaxLength(AboutMeTables.ValueLength);
            entity.Property(row => row.Label).HasMaxLength(AboutMeTables.LabelLength);
            entity.Property(row => row.Origin).HasMaxLength(AboutMeTables.OriginLength);
        });
}
