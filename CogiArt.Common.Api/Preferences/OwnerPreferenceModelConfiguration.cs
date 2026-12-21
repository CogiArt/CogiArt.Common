// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Preferences;

/// <summary>
/// Maps <see cref="OwnerPreference"/> to <c>owner_preference</c> with the names and checks the Klacks apps already use.
/// The foreign key to the owner table belongs to the app.
/// </summary>
internal static class OwnerPreferenceModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<OwnerPreference>(entity =>
        {
            entity.ToTable(OwnerPreferenceTables.Table, table =>
            {
                table.HasCheckConstraint(OwnerPreferenceTables.ThemeName, OwnerPreferenceTables.Theme);
                table.HasCheckConstraint(OwnerPreferenceTables.UiLanguageName, OwnerPreferenceTables.UiLanguage);
            });
            entity.HasKey(preference => preference.OwnerId);
            entity.Property(preference => preference.OwnerId).ValueGeneratedNever();
        });
}
