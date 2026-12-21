// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Transcription;

namespace CogiArt.Common.Api.Speech.Cleanup;

/// <summary>
/// Asks the local cleanup service to clean a dictated German text (fillers, repetitions, self-corrections, punctuation).
/// </summary>
public interface ISpeechCleaner
{
    /// <param name="text">The text after the name list</param>
    /// <param name="language">The language of the speech (de, en, fr or it); only German is cleaned</param>
    /// <param name="terms">The terms of the name list (built-in and the owner's)</param>
    /// <param name="timeLimit">The time the step may take, the whole step included; after it the result is
    /// <see cref="SpeechStepOutcome.TimedOut"/></param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<SpeechStepResult> CleanAsync(
        string text, string language, IReadOnlyList<string> terms, TimeSpan timeLimit, CancellationToken cancellationToken);
}
