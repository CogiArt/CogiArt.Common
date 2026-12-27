// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>Stores the details in the app's database and reads them for the about-me sections of a source.</summary>
/// <param name="context">The app's database context of the current scope</param>
/// <param name="time">Dates a change</param>
public sealed class OwnerAboutMeStore<TContext>(TContext context, TimeProvider time) : IOwnerAboutMeStore
    where TContext : DbContext
{
    // A row of its own that holds no value, so a deletion is dated too. It is no field and is never read as one.
    private const string ChangeStamp = "changed";

    public async Task<DateTime?> ReadChangedUtcAsync(CancellationToken cancellationToken)
    {
        var stamp = await context.Set<OwnerAboutMe>().AsNoTracking().FirstOrDefaultAsync(row => row.Field == ChangeStamp, cancellationToken);
        return stamp is null ? null : DateTime.SpecifyKind(stamp.UpdatedUtc, DateTimeKind.Utc);
    }

    public async Task<string?> ReadAsync(AboutMeField field, CancellationToken cancellationToken)
    {
        var key = AboutMeFields.Key(field);
        return await context.Set<OwnerAboutMe>().AsNoTracking().Where(row => row.Field == key).Select(row => row.Value)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AboutMeDetails> ReadAllAsync(CancellationToken cancellationToken)
    {
        var rows = await context.Set<OwnerAboutMe>().AsNoTracking().ToListAsync(cancellationToken);
        var values = new Dictionary<AboutMeField, string>();
        foreach (var row in rows)
        {
            if (AboutMeFields.Parse(row.Field) is { } field)
            {
                values[field] = row.Value;
            }
        }

        return new AboutMeDetails(values);
    }

    public async Task SaveAsync(AboutMeField field, string value, CancellationToken cancellationToken)
    {
        var key = AboutMeFields.Key(field);
        await WriteAsync(ChangeStamp, string.Empty, cancellationToken);
        if (value.Length == 0)
        {
            await context.Set<OwnerAboutMe>().Where(row => row.Field == key).ExecuteDeleteAsync(cancellationToken);
        }
        else
        {
            await WriteAsync(key, value, cancellationToken);
        }
    }

    public async Task DeleteAllAsync(CancellationToken cancellationToken)
    {
        await WriteAsync(ChangeStamp, string.Empty, cancellationToken);
        await context.Set<OwnerAboutMe>().Where(row => row.Field != ChangeStamp).ExecuteDeleteAsync(cancellationToken);
    }

    private Task<int> WriteAsync(string key, string value, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO owner_about_me (field, value, updated_utc) VALUES ({key}, {value}, {now})
            ON CONFLICT (field) DO UPDATE SET value = EXCLUDED.value, updated_utc = EXCLUDED.updated_utc
            """,
            cancellationToken);
    }
}
