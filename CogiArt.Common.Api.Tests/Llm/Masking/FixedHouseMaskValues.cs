// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Masking;

namespace CogiArt.Common.Api.Tests.Llm.Masking;

/// <summary>A house that always gives the same values for replacing; null stands for one that was never read.</summary>
/// <param name="values">The values, or null</param>
internal sealed class FixedHouseMaskValues(IReadOnlyList<LlmMaskValue>? values) : IHouseMaskValues
{
    public ValueTask<IReadOnlyList<LlmMaskValue>?> ReadAsync(CancellationToken cancellationToken) => ValueTask.FromResult(values);
}
