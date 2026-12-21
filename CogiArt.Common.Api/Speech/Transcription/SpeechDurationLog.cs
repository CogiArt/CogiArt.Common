// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// Writes the one Information line of a transcription: how long the recognition, the cleanup and the AI correction took (whole
/// milliseconds, 0 for a step that did not run), the seconds of audio (one decimal, invariant), the outcome (<see cref="Ok"/> or the
/// failure kind), the correction outcome, the recognition model sent and the correction model asked. Numbers and ids only: never the
/// audio, a text, a term, a key or an address.
/// </summary>
public static class SpeechDurationLog
{
    public const string Ok = "ok";
    public const string Message =
        "Speech transcription: {TranscribeMs} ms, cleanup {CleanupMs} ms, correction {CorrectionMs} ms, audio {AudioSeconds} s, "
        + "outcome {Outcome}, correction {Correction}, model {ModelId}, correction model {CorrectionModelId}";

    private const string AudioSecondsFormat = "0.0";
    private const string None = "-";

    /// <param name="logger">Receives the line</param>
    /// <param name="transcribe">How long the recognition took</param>
    /// <param name="refined">The improved text with the times of its steps; null on a failure</param>
    /// <param name="audioSeconds">The seconds of audio</param>
    /// <param name="outcome"><see cref="Ok"/> or the failure kind</param>
    /// <param name="modelId">The recognition model sent</param>
    public static void Write(ILogger logger, TimeSpan transcribe, RefinedTranscript? refined, double audioSeconds, string outcome, string modelId) =>
        logger.LogInformation(
            Message,
            (long)transcribe.TotalMilliseconds,
            (long)(refined?.CleanupTime ?? TimeSpan.Zero).TotalMilliseconds,
            (long)(refined?.CorrectionTime ?? TimeSpan.Zero).TotalMilliseconds,
            audioSeconds.ToString(AudioSecondsFormat, CultureInfo.InvariantCulture),
            outcome,
            refined?.Correction ?? None,
            modelId,
            refined?.CorrectionModelId ?? None);
}
