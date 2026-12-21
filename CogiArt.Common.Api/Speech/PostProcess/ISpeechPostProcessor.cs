// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Transcription;

namespace CogiArt.Common.Api.Speech.PostProcess;

/// <summary>
/// Asks the model of the post-processing to smooth (fillers out) and correct (mishearings, names of the list) a recognised text in one call.
/// </summary>
public interface ISpeechPostProcessor
{
    /// <param name="text">The text after the name list</param>
    /// <param name="language">The language of the speech (de, en, fr or it)</param>
    /// <param name="terms">The terms of the name list (built-in and the owner's)</param>
    /// <param name="timeLimit">The time the step may take, the whole step included; after it the result is
    /// <see cref="SpeechStepOutcome.TimedOut"/></param>
    /// <param name="modelAsked">Told the id of the model right before it is asked; null when the caller does not need it</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<SpeechStepResult> PostProcessAsync(
        string text,
        string language,
        IReadOnlyList<string> terms,
        TimeSpan timeLimit,
        Action<string>? modelAsked,
        CancellationToken cancellationToken);
}
