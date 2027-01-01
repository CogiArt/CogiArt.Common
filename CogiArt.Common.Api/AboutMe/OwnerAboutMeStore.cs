// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// Stores the facts in the app's database and reads them for the about-me sections of a source. Rows an earlier version wrote as
/// subjects are read, changed and deleted as pastimes; they keep their kind in the table, so that version still finds them.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
/// <param name="time">Dates a change</param>
public sealed class OwnerAboutMeStore<TContext>(TContext context, TimeProvider time) : IOwnerAboutMeStore
    where TContext : DbContext
{
    // A row of its own without a kind, so a deletion is dated too. It is no fact and is never read as one.
    private const string ChangeStamp = "changed";

    private static readonly string PastimeKey = AboutMeKinds.Key(AboutMeKind.Hobby);
    private static readonly string SubjectKey = AboutMeKinds.Key(AboutMeKind.Interest);

    public async Task<IReadOnlyList<string>> ReadAsync(AboutMeKind kind, CancellationToken cancellationToken) =>
        Once(await OfKind(kind).OrderBy(row => row.ChangedUtc).ThenBy(row => row.Id).ToListAsync(cancellationToken))
            .Select(row => row.Label.Length == 0 ? row.Value : row.Label + AboutMeKinds.LabelSeparator + row.Value)
            .ToList();

    public async Task<IReadOnlyList<OwnerAboutMe>> ReadRowsAsync(CancellationToken cancellationToken)
    {
        var rows = await context.Set<OwnerAboutMe>().AsNoTracking().OrderBy(row => row.ChangedUtc).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        foreach (var row in rows.Where(row => row.Kind == SubjectKey))
        {
            row.Kind = PastimeKey;
        }

        return Once(rows.Where(row => AboutMeKinds.Parse(row.Kind) is not null)).ToList();
    }

    public async Task<DateTime?> ReadChangedUtcAsync(CancellationToken cancellationToken)
    {
        var stamp = await context.Set<OwnerAboutMe>().AsNoTracking().FirstOrDefaultAsync(row => row.Id == ChangeStamp, cancellationToken);
        return stamp is null ? null : DateTime.SpecifyKind(stamp.ChangedUtc, DateTimeKind.Utc);
    }

    public async Task<bool> SaveAsync(AboutMeKind kind, string? id, string value, string label, CancellationToken cancellationToken)
    {
        var key = AboutMeKinds.Key(kind);
        var multiple = AboutMeKinds.Multiple(kind);
        var rowId = multiple ? id : key;
        if (multiple && rowId is null)
        {
            if (value.Length == 0)
            {
                return true;
            }

            // Counted as shown: a twin nobody sees takes no room, and none is added.
            var shown = Once(await OfKind(kind).ToListAsync(cancellationToken)).ToList();
            if (kind == AboutMeKind.Hobby && shown.Any(row => string.Equals(row.Value, value, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (shown.Count >= AboutMeKinds.MaxRows(kind))
            {
                return false;
            }

            rowId = Guid.NewGuid().ToString("N");
        }
        else if (multiple && !await OfKind(kind).AnyAsync(row => row.Id == rowId, cancellationToken))
        {
            return false;
        }

        if (kind == AboutMeKind.Hobby && id is not null)
        {
            await DeleteTwinsAsync(rowId!, cancellationToken);
        }

        if (value.Length > 0)
        {
            await StampAsync(cancellationToken);
            await WriteAsync(rowId!, key, value, label, cancellationToken);
        }
        else if (await OfKind(kind).AnyAsync(row => row.Id == rowId, cancellationToken))
        {
            await StampAsync(cancellationToken);
            await OfKind(kind).Where(row => row.Id == rowId).ExecuteDeleteAsync(cancellationToken);
        }

        return true;
    }

    public async Task DeleteAllAsync(CancellationToken cancellationToken)
    {
        var facts = context.Set<OwnerAboutMe>().Where(row => row.Id != ChangeStamp);
        if (await facts.AnyAsync(cancellationToken))
        {
            await StampAsync(cancellationToken);
            await facts.ExecuteDeleteAsync(cancellationToken);
        }
    }

    private IQueryable<OwnerAboutMe> OfKind(AboutMeKind kind)
    {
        string[] keys = kind switch
        {
            AboutMeKind.Hobby => [PastimeKey, SubjectKey],
            AboutMeKind.Interest => [],
            _ => [AboutMeKinds.Key(kind)],
        };
        return context.Set<OwnerAboutMe>().AsNoTracking().Where(row => keys.Contains(row.Kind));
    }

    // The same pastime in both earlier fields is shown once.
    private static IEnumerable<OwnerAboutMe> Once(IEnumerable<OwnerAboutMe> rows) =>
        rows.DistinctBy(row => row.Kind == PastimeKey || row.Kind == SubjectKey ? row.Value.ToUpperInvariant() : row.Id);

    // Else the one that was not shown would come back once the shown one is changed or gone.
    private async Task DeleteTwinsAsync(string id, CancellationToken cancellationToken)
    {
        var rows = await OfKind(AboutMeKind.Hobby).ToListAsync(cancellationToken);
        var value = rows.Single(row => row.Id == id).Value;
        var twins = rows.Where(row => row.Id != id && string.Equals(row.Value, value, StringComparison.OrdinalIgnoreCase)).Select(row => row.Id).ToList();
        await context.Set<OwnerAboutMe>().Where(row => twins.Contains(row.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    private Task<int> StampAsync(CancellationToken cancellationToken) => WriteAsync(ChangeStamp, string.Empty, string.Empty, string.Empty, cancellationToken);

    private Task<int> WriteAsync(string id, string kind, string value, string label, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO owner_about_me (id, kind, value, label, changed_utc, origin) VALUES ({id}, {kind}, {value}, {label}, {now}, {AboutMeOrigins.Owner})
            ON CONFLICT (id) DO UPDATE SET value = EXCLUDED.value, label = EXCLUDED.label, changed_utc = EXCLUDED.changed_utc, origin = EXCLUDED.origin
            """,
            cancellationToken);
    }
}
