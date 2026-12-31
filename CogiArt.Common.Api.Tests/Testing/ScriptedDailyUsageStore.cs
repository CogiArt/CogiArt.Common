// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Usage;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>A daily count store whose write does what the test says; by default it keeps the call.</summary>
internal sealed class ScriptedDailyUsageStore : ILlmDailyUsageStore
{
    internal List<LlmCallRecord> Added { get; } = [];

    internal Func<Task>? OnAdd { get; set; }

    public async Task AddAsync(LlmCallRecord call, CancellationToken cancellationToken)
    {
        if (OnAdd is not null)
        {
            await OnAdd();
        }

        cancellationToken.ThrowIfCancellationRequested();
        Added.Add(call);
    }

    public Task<LlmDailyUsage?> FindAsync(DateOnly day, CancellationToken cancellationToken) => Task.FromResult<LlmDailyUsage?>(null);
}
