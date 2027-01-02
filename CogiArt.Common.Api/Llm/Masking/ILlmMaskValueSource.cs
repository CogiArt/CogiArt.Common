// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// The app's own values that are replaced in every request to a cloud model, besides the values of a fixed shape the library finds
/// itself. It is read at every call and lives as long as the app, because a resolved model can outlive the scope it came from.
/// </summary>
public interface ILlmMaskValueSource
{
    /// <param name="cancellationToken">Cancels the read</param>
    /// <returns>
    /// The values, always in the same order so that each keeps its number; an empty list when only values of a fixed shape are
    /// replaced; null when the values are not known now, and then the request is not sent
    /// </returns>
    ValueTask<IReadOnlyList<LlmMaskValue>?> ReadAsync(CancellationToken cancellationToken);
}
