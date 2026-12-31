// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Usage;

/// <summary>
/// The model calls of one calendar date in the app's time zone: numbers only, no content, model or provider.
/// </summary>
public class LlmDailyUsage
{
    public DateOnly Day { get; set; }

    public long InputTokens { get; set; }

    public long OutputTokens { get; set; }

    public long Calls { get; set; }

    public long FailedCalls { get; set; }

    public long EstimatedCalls { get; set; }
}
