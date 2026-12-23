// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Profile;

/// <summary>Maps <see cref="OwnerProfile"/> to <c>owner_profile_setting</c>.</summary>
internal static class ProfileModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<OwnerProfile>(entity =>
        {
            entity.ToTable(ProfileTables.Profile, table => table.HasCheckConstraint(ProfileTables.SingleRowName, ProfileTables.SingleRow));
            entity.HasKey(profile => profile.Id);
            entity.Property(profile => profile.Id).ValueGeneratedNever();
            entity.Property(profile => profile.Name).HasMaxLength(AppLinkLimits.NameLength);
            entity.Property(profile => profile.Picture).HasMaxLength(SharedPictureRules.MaxBytes);
        });
}
