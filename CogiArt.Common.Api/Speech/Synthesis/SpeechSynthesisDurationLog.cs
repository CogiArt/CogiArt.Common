// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Speech.Synthesis;

/// <summary>
/// Writes the one Information line of a synthesis: how long the voice took (whole milliseconds, 0 when nothing was sent), the length
/// of the prepared text in characters, the seconds of audio (one decimal, invariant, 0.0 without audio), the outcome (<see cref="Ok"/>,
/// <see cref="Nothing"/>, <see cref="TooLong"/> or the failure kind), the voice and the voice model. Numbers and ids only: never the
/// text, the audio, a key or an address.
/// </summary>
public static class SpeechSynthesisDurationLog
{
    public const string Ok = "ok";
    public const string Nothing = "nothing";
    public const string TooLong = "too-long";
    public const string Message =
        "Speech synthesis: {SynthesizeMs} ms, prepared {PreparedChars} chars, audio {AudioSeconds} s, outcome {Outcome}, voice {VoiceId}, model {ModelId}";

    private const string AudioSecondsFormat = "0.0";

    /// <param name="logger">Receives the line</param>
    /// <param name="synthesize">How long the voice took; zero when nothing was sent</param>
    /// <param name="preparedChars">The length of the prepared text; 0 when nothing speakable was left</param>
    /// <param name="audioSeconds">The seconds of audio; 0 without audio</param>
    /// <param name="outcome"><see cref="Ok"/>, <see cref="Nothing"/>, <see cref="TooLong"/> or the failure kind</param>
    /// <param name="voiceId">The voice that applies</param>
    public static void Write(ILogger logger, TimeSpan synthesize, int preparedChars, double audioSeconds, string outcome, string voiceId) =>
        logger.LogInformation(
            Message,
            (long)synthesize.TotalMilliseconds,
            preparedChars,
            audioSeconds.ToString(AudioSecondsFormat, CultureInfo.InvariantCulture),
            outcome,
            voiceId,
            SpeechModelIds.Voice);
}
