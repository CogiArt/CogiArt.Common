// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>
/// Finds the app's model for the AI correction of a recognised text, at the moment of the call. The default
/// <see cref="NoSpeechCorrectionModel"/> finds none, so the correction is skipped.
/// </summary>
public interface ISpeechCorrectionModelResolver
{
    /// <param name="cancellationToken">Cancels the search</param>
    /// <returns>The model; null when the app has no usable model now</returns>
    Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken);
}
