// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.PostProcess;

/// <summary>
/// How an app post-processes a recognised text (<see cref="KcSpeechOptions.PostProcessing"/>). <see cref="Separate"/> (the default):
/// the local cleanup service, then the AI correction of the app's correction model. <see cref="Merged"/>: one call of the model chosen
/// for the post-processing smooths and corrects together; the local cleanup and the AI correction are not asked.
/// </summary>
public enum SpeechPostProcessingMode
{
    Separate,
    Merged,
}
