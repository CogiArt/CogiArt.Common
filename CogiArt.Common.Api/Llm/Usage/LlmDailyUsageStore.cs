// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Llm.Usage;

/// <summary>
/// Stores the daily count. One statement adds a call to the row of its day, so two calls at once lose nothing, and removes the rows
/// older than <see cref="LlmDailyUsageLimits.RetentionDays"/>.
/// </summary>
/// <param name="context">The app's database context that applied the library's model</param>
public sealed class LlmDailyUsageStore<TContext>(TContext context) : ILlmDailyUsageStore
    where TContext : DbContext
{
    public Task AddAsync(LlmCallRecord call, CancellationToken cancellationToken)
    {
        var oldestKept = call.Day.AddDays(-LlmDailyUsageLimits.RetentionDays);
        var failed = call.Failed ? 1L : 0L;
        var estimated = call.Estimated ? 1L : 0L;
        return context.Database.ExecuteSqlAsync(
            $"""
            WITH pruned AS (DELETE FROM llm_daily_usage WHERE day < {oldestKept})
            INSERT INTO llm_daily_usage AS usage (day, input_tokens, output_tokens, calls, failed_calls, estimated_calls)
            VALUES ({call.Day}, {call.InputTokens}, {call.OutputTokens}, 1, {failed}, {estimated})
            ON CONFLICT (day) DO UPDATE SET
                input_tokens = usage.input_tokens + EXCLUDED.input_tokens,
                output_tokens = usage.output_tokens + EXCLUDED.output_tokens,
                calls = usage.calls + EXCLUDED.calls,
                failed_calls = usage.failed_calls + EXCLUDED.failed_calls,
                estimated_calls = usage.estimated_calls + EXCLUDED.estimated_calls
            """,
            cancellationToken);
    }

    public Task<LlmDailyUsage?> FindAsync(DateOnly day, CancellationToken cancellationToken) =>
        context.Set<LlmDailyUsage>().AsNoTracking().SingleOrDefaultAsync(usage => usage.Day == day, cancellationToken);
}
