// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Usage;

/// <summary>Today's count as the UI reads it; <paramref name="Counted"/> is false when the app does not count.</summary>
public sealed record LlmDailyUsageView(
    bool Counted, DateOnly Day, long InputTokens, long OutputTokens, long Calls, long FailedCalls, long EstimatedCalls);
