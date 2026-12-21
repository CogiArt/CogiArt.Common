// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Usage;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// A usage meter for tests: a call fits while its estimate is at most <see cref="Budget"/>; every recorded call is kept.
/// </summary>
internal sealed class RecordingUsageMeter : ILlmUsageMeter
{
    internal int Budget { get; set; } = int.MaxValue;

    internal List<int> Asked { get; } = [];

    internal List<(int Input, int Output)> Added { get; } = [];

    public Task<bool> MayCallAsync(int estimatedTokens, CancellationToken cancellationToken)
    {
        Asked.Add(estimatedTokens);
        return Task.FromResult(estimatedTokens <= Budget && Budget > 0);
    }

    public Task RecordAsync(int inputTokens, int outputTokens)
    {
        Added.Add((inputTokens, outputTokens));
        return Task.CompletedTask;
    }
}
