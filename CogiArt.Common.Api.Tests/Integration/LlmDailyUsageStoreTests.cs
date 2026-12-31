// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Usage;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>The daily count in the database.</summary>
[TestFixture]
[NonParallelizable]
public class LlmDailyUsageStoreTests
{
    private const int ParallelCalls = 20;

    private static readonly DateOnly Day = new(2026, 12, 30);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Calls_of_one_day_add_up_in_one_row()
    {
        await AddAsync(new LlmCallRecord(Day, 10, 2, false, false));
        await AddAsync(new LlmCallRecord(Day, 5, 1, true, true));

        var row = (await RowsAsync()).ShouldHaveSingleItem();
        (row.Day, row.InputTokens, row.OutputTokens, row.Calls, row.FailedCalls, row.EstimatedCalls)
            .ShouldBe((Day, 15L, 3L, 2L, 1L, 1L));
    }

    [Test]
    public async Task Calls_at_once_lose_nothing()
    {
        await Task.WhenAll(Enumerable.Range(0, ParallelCalls).Select(_ => AddAsync(new LlmCallRecord(Day, 3, 1, false, false))));

        var row = (await RowsAsync()).ShouldHaveSingleItem();
        (row.InputTokens, row.OutputTokens, row.Calls).ShouldBe((3L * ParallelCalls, ParallelCalls, ParallelCalls));
    }

    [Test]
    public async Task A_row_older_than_the_retention_is_removed_by_the_next_call()
    {
        var kept = Day.AddDays(-LlmDailyUsageLimits.RetentionDays);
        await AddAsync(new LlmCallRecord(kept.AddDays(-1), 1, 1, false, false));
        await AddAsync(new LlmCallRecord(kept, 1, 1, false, false));

        await AddAsync(new LlmCallRecord(Day, 1, 1, false, false));

        (await RowsAsync()).Select(row => row.Day).ShouldBe([kept, Day]);
    }

    private static CountingTestDbContext Context() => new(
        new DbContextOptionsBuilder<CountingTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

    private static async Task AddAsync(LlmCallRecord call)
    {
        await using var context = Context();
        await new LlmDailyUsageStore<CountingTestDbContext>(context).AddAsync(call, CancellationToken.None);
    }

    private static async Task<List<LlmDailyUsage>> RowsAsync()
    {
        await using var context = Context();
        return await context.Set<LlmDailyUsage>().OrderBy(row => row.Day).ToListAsync();
    }
}
