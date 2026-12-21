// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Correction;

namespace CogiArt.Common.Api.Speech.PostProcess;

/// <summary>
/// Finds the model of the merged post-processing of a recognised text (<see cref="SpeechPostProcessingMode.Merged"/>), at the moment of
/// the call. The default <see cref="NoSpeechPostProcessModel"/> finds none, so the text stays as the name list made it.
/// </summary>
public interface ISpeechPostProcessModelResolver
{
    /// <param name="cancellationToken">Cancels the search</param>
    /// <returns>The model; null when the app has no usable model for the post-processing now</returns>
    Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken);
}
