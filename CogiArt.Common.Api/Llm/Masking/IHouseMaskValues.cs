// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Values the house hands out only to replace them. Internal on purpose: the masking client takes them itself and no public member of the
/// library returns one. An app sees one only where its own text already held it.
/// </summary>
internal interface IHouseMaskValues
{
    /// <returns>Empty without a house or when it gives none; null when the house gave the right and was not read since the start</returns>
    ValueTask<IReadOnlyList<LlmMaskValue>?> ReadAsync(CancellationToken cancellationToken);
}
