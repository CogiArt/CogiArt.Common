// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Transcription;

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>
/// Asks the app's correction model to fix obvious mishearings of a recognised text.
/// </summary>
public interface ISpeechAiCorrector
{
    /// <param name="text">The text after the name list</param>
    /// <param name="language">The language of the speech (de, en, fr or it)</param>
    /// <param name="terms">The terms of the name list (built-in and the owner's)</param>
    /// <param name="timeLimit">The time the step may take, the whole step included; after it the result is
    /// <see cref="SpeechStepOutcome.TimedOut"/></param>
    /// <param name="modelAsked">Told the id of the model right before it is asked, so a caller that stops waiting earlier (a model
    /// that ignores its cancellation) still knows which model it was; null when the caller does not need it</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<SpeechStepResult> CorrectAsync(
        string text,
        string language,
        IReadOnlyList<string> terms,
        TimeSpan timeLimit,
        Action<string>? modelAsked,
        CancellationToken cancellationToken);
}
