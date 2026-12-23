// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Sections;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Profile;

/// <summary>
/// Stores the profile in the app's database and reads it for the profile section of a source.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
/// <param name="time">Dates a change</param>
public sealed class OwnerProfileStore<TContext>(TContext context, TimeProvider time) : IOwnerProfileStore, ISharedProfileReader
    where TContext : DbContext
{
    public Task<OwnerProfile?> FindAsync(CancellationToken cancellationToken) =>
        context.Set<OwnerProfile>().AsNoTracking().FirstOrDefaultAsync(cancellationToken);

    public async Task<SharedProfile> ReadAsync(CancellationToken cancellationToken)
    {
        var profile = await FindAsync(cancellationToken);
        return new SharedProfile(profile?.Name ?? string.Empty, profile?.Picture);
    }

    public Task SaveNameAsync(string name, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO owner_profile_setting (id, name, updated_utc) VALUES ({ProfileTables.SingleRowId}, {name}, {now})
            ON CONFLICT (id) DO UPDATE SET name = EXCLUDED.name, updated_utc = EXCLUDED.updated_utc
            """,
            cancellationToken);
    }

    public Task SavePictureAsync(byte[]? picture, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return picture is null
            ? context.Set<OwnerProfile>().ExecuteUpdateAsync(
                setters => setters.SetProperty(profile => profile.Picture, (byte[]?)null).SetProperty(profile => profile.UpdatedUtc, now),
                cancellationToken)
            : context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO owner_profile_setting (id, name, picture, updated_utc) VALUES ({ProfileTables.SingleRowId}, '', {picture}, {now})
                ON CONFLICT (id) DO UPDATE SET picture = EXCLUDED.picture, updated_utc = EXCLUDED.updated_utc
                """,
                cancellationToken);
    }
}
