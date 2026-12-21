// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Status;

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// The outcome of one transcription: the text, or the kind of failure (never both).
/// </summary>
/// <param name="Text">The transcribed text; null on a failure</param>
/// <param name="Failure">The kind of failure; null on success</param>
/// <param name="RetryAfterSeconds">With <see cref="SpeechFailureKind.Busy"/>: how long the service asked to wait, at most one hour;
/// null when it named none</param>
/// <param name="BeforeCleanup">The text before the local cleanup when the cleanup changed it; null otherwise</param>
/// <param name="Correction">What came of the correction, one of <see cref="SpeechCorrectionOutcomes"/>; null on a failure and for the
/// raw answer of a recognition service</param>
public sealed record SpeechTranscriptionResult(
    string? Text, SpeechFailureKind? Failure, int? RetryAfterSeconds, string? BeforeCleanup = null, string? Correction = null)
{
    public static SpeechTranscriptionResult Transcribed(string text, string? beforeCleanup = null, string? correction = null) =>
        new(text, null, null, beforeCleanup, correction);

    public static SpeechTranscriptionResult Failed(SpeechFailureKind kind, int? retryAfterSeconds = null) => new(null, kind, retryAfterSeconds);
}
