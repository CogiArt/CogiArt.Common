// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Core.Text;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>
/// Keeps what the owner is told until it was seen. The name and the number of notices come from outside, so they are bounded: a notice
/// closes an older open one of the same kind and name, and with <see cref="MaxOpenPerKind"/> open ones of a kind the newest of them. The
/// new one has an id of its own, so marking the closed one as seen leaves it open, and the closed row still keeps its id from being told
/// again. Above <see cref="MaxKept"/> the oldest rows that are no longer open are deleted.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
/// <param name="time">Dates the moment a notice was seen</param>
public sealed class OwnerNoticeStore<TContext>(TContext context, TimeProvider time) : IOwnerSecurityNotices, IOwnerNoticeStore
    where TContext : DbContext
{
    public const int MaxKept = 200;
    public const int MaxOpenPerKind = 10;

    public async Task NoticeAsync(Guid id, OwnerSecurityNoticeKind kind, string name, DateTime occurredUtc)
    {
        var none = CancellationToken.None;
        var shown = TextSanitizer.CleanName(name, OwnerNotice.NameLength);
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_notice (id, kind, name, occurred_utc) VALUES ({id}, {(int)kind}, {shown}, {occurredUtc}) ON CONFLICT (id) DO NOTHING",
            none);
        await context.Database.ExecuteSqlAsync(
            $"""
            WITH ranked AS (
                SELECT id, name, occurred_utc, row_number() OVER (PARTITION BY name ORDER BY occurred_utc DESC, id) AS repeated
                FROM owner_notice WHERE seen_utc IS NULL AND kind = {(int)kind}),
            counted AS (
                SELECT id, row_number() OVER (ORDER BY occurred_utc, id) AS position, count(*) OVER () AS open
                FROM ranked WHERE repeated = 1)
            UPDATE owner_notice SET seen_utc = {time.GetUtcNow().UtcDateTime} WHERE id IN (
                SELECT id FROM ranked WHERE repeated > 1
                UNION ALL
                SELECT id FROM counted WHERE position >= {MaxOpenPerKind} AND position < open)
            """,
            none);
        await context.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM owner_notice WHERE id IN (
                SELECT id FROM owner_notice WHERE seen_utc IS NOT NULL ORDER BY occurred_utc, id
                LIMIT GREATEST((SELECT count(*) FROM owner_notice) - {MaxKept}, 0))
            """,
            none);
    }

    public async Task<OwnerNoticesAnswer> ReadOpenAsync(int count, CancellationToken cancellationToken)
    {
        var open = context.Set<OwnerNotice>().AsNoTracking().Where(notice => notice.SeenUtc == null);
        var newest = await open.OrderByDescending(notice => notice.OccurredUtc).ThenBy(notice => notice.Id).Take(count)
            .ToListAsync(cancellationToken);
        return new OwnerNoticesAnswer(
            [.. newest.Select(notice => new OwnerNoticeSummary(notice.Id, notice.Kind.ToString(), notice.Name, notice.OccurredUtc))],
            Math.Max(await open.CountAsync(cancellationToken) - newest.Count, 0),
            await open.MinAsync(notice => (DateTime?)notice.OccurredUtc, cancellationToken));
    }

    public Task MarkSeenAsync(IReadOnlyCollection<Guid> ids)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return context.Set<OwnerNotice>().Where(notice => notice.SeenUtc == null && ids.Contains(notice.Id))
            .ExecuteUpdateAsync(set => set.SetProperty(notice => notice.SeenUtc, now), CancellationToken.None);
    }
}
