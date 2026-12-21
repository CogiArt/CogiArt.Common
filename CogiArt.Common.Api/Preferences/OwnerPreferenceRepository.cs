// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Preferences;

/// <summary>
/// Stores the display preferences of one owner in the app's database. Each save is one atomic upsert that writes only its own column
/// and the time of the change: without a row it inserts one, and against a racing insert (the first sign-in sends the theme and the
/// language at once) it becomes an update of that column, so neither value is lost and no unique violation is raised.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class OwnerPreferenceRepository<TContext>(TContext context) : IOwnerPreferenceRepository
    where TContext : DbContext
{
    public Task<OwnerPreference?> FindAsync(int ownerId, CancellationToken cancellationToken) =>
        context.Set<OwnerPreference>().AsNoTracking().FirstOrDefaultAsync(preference => preference.OwnerId == ownerId, cancellationToken);

    public Task SaveThemeAsync(int ownerId, string theme, DateTime updatedUtc, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO owner_preference (owner_id, theme, updated_utc) VALUES ({ownerId}, {theme}, {updatedUtc})
            ON CONFLICT (owner_id) DO UPDATE SET theme = EXCLUDED.theme, updated_utc = EXCLUDED.updated_utc
            """,
            cancellationToken);

    public Task SaveUiLanguageAsync(int ownerId, string uiLanguage, DateTime updatedUtc, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO owner_preference (owner_id, ui_language, updated_utc) VALUES ({ownerId}, {uiLanguage}, {updatedUtc})
            ON CONFLICT (owner_id) DO UPDATE SET ui_language = EXCLUDED.ui_language, updated_utc = EXCLUDED.updated_utc
            """,
            cancellationToken);
}
