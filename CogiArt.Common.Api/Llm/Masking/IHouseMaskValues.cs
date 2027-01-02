// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Values the house hands out only to replace them. Internal on purpose: the masking client takes them itself, so no code of an app
/// ever holds one.
/// </summary>
internal interface IHouseMaskValues
{
    /// <returns>Empty without a house or when it gives none; null when a house is set up and was never read</returns>
    ValueTask<IReadOnlyList<LlmMaskValue>?> ReadAsync(CancellationToken cancellationToken);
}
