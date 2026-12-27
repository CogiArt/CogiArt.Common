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
            entity.HasKey(row => row.Field);
            entity.Property(row => row.Field).HasMaxLength(AboutMeTables.FieldKeyLength);
            entity.Property(row => row.Value).HasMaxLength(AboutMeTables.ValueLength);
        });
}
