// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Masking;

namespace CogiArt.Common.Api.Tests.Llm.Masking;

/// <summary>A value source that always gives the same values; null stands for values that are not known.</summary>
/// <param name="values">The values, or null</param>
internal sealed class FixedMaskValues(IReadOnlyList<LlmMaskValue>? values) : ILlmMaskValueSource
{
    public FixedMaskValues()
        : this([])
    {
    }

    public ValueTask<IReadOnlyList<LlmMaskValue>?> ReadAsync(CancellationToken cancellationToken) => ValueTask.FromResult(values);
}
