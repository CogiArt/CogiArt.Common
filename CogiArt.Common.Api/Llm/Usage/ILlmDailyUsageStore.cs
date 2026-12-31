// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Usage;

public interface ILlmDailyUsageStore
{
    Task AddAsync(LlmCallRecord call, CancellationToken cancellationToken);

    Task<LlmDailyUsage?> FindAsync(DateOnly day, CancellationToken cancellationToken);
}
