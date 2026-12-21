// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// The recognised text after its improvement. <see cref="ToString"/> names the type only, so the text never reaches a log by accident.
/// </summary>
/// <param name="Text">The text for the input field</param>
/// <param name="BeforeCleanup">The text before the cleanup (after the name list) when the cleanup changed it; null otherwise</param>
/// <param name="Correction">What came of the post-processing, one of <see cref="SpeechCorrectionOutcomes"/></param>
/// <param name="CleanupTime">How long the cleanup took; zero when it did not run</param>
/// <param name="CorrectionTime">How long the AI correction took; zero when it did not run</param>
/// <param name="CorrectionModelId">The model the AI correction asked; null when it asked none</param>
public sealed record RefinedTranscript(
    string Text,
    string? BeforeCleanup,
    string Correction,
    TimeSpan CleanupTime = default,
    TimeSpan CorrectionTime = default,
    string? CorrectionModelId = null)
{
    public override string ToString() => nameof(RefinedTranscript);
}
