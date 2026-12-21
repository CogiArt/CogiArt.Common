// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Usage;

/// <summary>
/// The default <see cref="ILlmUsageMeter"/> of an app without a token budget: every call may be made and nothing is recorded.
/// </summary>
public sealed class UnlimitedLlmUsageMeter : ILlmUsageMeter
{
    public Task<bool> MayCallAsync(int estimatedTokens, CancellationToken cancellationToken) => Task.FromResult(true);

    public Task RecordAsync(int inputTokens, int outputTokens) => Task.CompletedTask;
}
