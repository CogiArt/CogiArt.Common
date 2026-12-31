// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Usage;

/// <summary>
/// Reads today's count; a day without a call is zero.
/// </summary>
/// <param name="time">Gives today's date in the app's time zone</param>
/// <param name="store">The daily count; null when the app does not count</param>
public sealed class LlmDailyUsageReader(TimeProvider time, ILlmDailyUsageStore? store = null)
{
    public async Task<LlmDailyUsageView> TodayAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        var row = store is null ? null : await store.FindAsync(today, cancellationToken);
        return new LlmDailyUsageView(
            store is not null,
            today,
            row?.InputTokens ?? 0,
            row?.OutputTokens ?? 0,
            row?.Calls ?? 0,
            row?.FailedCalls ?? 0,
            row?.EstimatedCalls ?? 0);
    }
}
