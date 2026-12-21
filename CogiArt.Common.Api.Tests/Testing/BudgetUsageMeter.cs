// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Usage;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// A token budget for the tests: a call fits while the tokens used so far plus its estimate stay within the budget; every reported call
/// adds its tokens.
/// </summary>
/// <param name="budget">The most tokens of the day</param>
/// <param name="usedBefore">Tokens used before the test</param>
internal sealed class BudgetUsageMeter(int budget, int usedBefore = 0) : ILlmUsageMeter
{
    internal int Used { get; private set; } = usedBefore;

    internal List<int> Asked { get; } = [];

    internal List<(int Input, int Output)> Recorded { get; } = [];

    public Task<bool> MayCallAsync(int estimatedTokens, CancellationToken cancellationToken)
    {
        Asked.Add(estimatedTokens);
        return Task.FromResult((long)Used + estimatedTokens <= budget);
    }

    public Task RecordAsync(int inputTokens, int outputTokens)
    {
        Recorded.Add((inputTokens, outputTokens));
        Used += inputTokens + outputTokens;
        return Task.CompletedTask;
    }
}
