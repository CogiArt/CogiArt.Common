// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>The bound of <c>owner_notice</c>: above it the oldest rows that are no longer open are deleted.</summary>
internal static class OwnerNoticeRows
{
    internal const int MaxKept = 200;

    internal static Task TrimAsync(DbContext context) =>
        context.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM owner_notice WHERE id IN (
                SELECT id FROM owner_notice WHERE seen_utc IS NOT NULL ORDER BY occurred_utc, id
                LIMIT GREATEST((SELECT count(*) FROM owner_notice) - {MaxKept}, 0))
            """,
            CancellationToken.None);
}
