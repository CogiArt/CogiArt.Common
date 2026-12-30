// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Notices;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>
/// Writes a notice on the context that stores the change it is about, inside its transaction, so the two are stored together or not at
/// all. The open notice of the same kind is closed and a new one, with an id of its own, takes its place. A closed one that named a value
/// of its own gets its row of the sign-in log (<see cref="OwnerNoticeTrace"/>); the count of a counting one is carried on by the new one.
/// </summary>
internal static class OwnerNoticeWriter
{
    /// <param name="context">The context of the change, with its transaction open</param>
    /// <param name="kind">What happened</param>
    /// <param name="occurredUtc">When it happened</param>
    /// <param name="value">The name of the notice; left out it counts how often this happened since the owner last saw it</param>
    /// <returns>False, and nothing written, when the context keeps no notices of the library</returns>
    internal static async Task<bool> WriteAsync(
        DbContext context, OwnerSecurityNoticeKind kind, DateTime occurredUtc, string? value = null)
    {
        if (context.Model.FindEntityType(typeof(OwnerNotice)) is null)
        {
            return false;
        }

        var none = CancellationToken.None;
        if (value is not null)
        {
            var closed = await context.Set<OwnerNotice>()
                .FromSql($"UPDATE owner_notice SET seen_utc = {occurredUtc} WHERE seen_utc IS NULL AND kind = {(int)kind} RETURNING *")
                .AsNoTracking()
                .ToListAsync(none);
            // A value is named by the retention only, whose row does not depend on the app's sessions.
            await OwnerNoticeTrace.WriteAsync(context, closed, appSessions: false);
        }

        await context.Database.ExecuteSqlAsync(
            $"""
            WITH closed AS (
                UPDATE owner_notice SET seen_utc = {occurredUtc} WHERE seen_utc IS NULL AND kind = {(int)kind} RETURNING name)
            INSERT INTO owner_notice (id, kind, name, occurred_utc)
            SELECT {Guid.NewGuid()}, {(int)kind}, COALESCE({value}::text,
                (1 + COALESCE(max(CASE WHEN name ~ '^[0-9]+$' THEN name::bigint END), 0))::text), {occurredUtc}
            FROM closed
            """,
            none);
        await OwnerNoticeRows.TrimAsync(context);
        return true;
    }
}
