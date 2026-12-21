// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only


using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;

namespace CogiArt.Common.Api.Speech.Cleanup;

/// <summary>
/// How the library talks to the local cleanup service: the one language it cleans (<see cref="Language"/>, German as <see cref="SpeechRules.German"/>; the word lists of the guard are
/// German only; its time is the share of <see cref="Transcription.SpeechPostProcessingLimits"/>), the fixed cap of the output tokens and the temperature of the call, how
/// many terms and characters of terms the dictionary line carries, the seconds of the health check of the settings, how much of an
/// answer is read, and the hint about slowness: of the last <see cref="SlowWindow"/> cleanups that reached the service, at least
/// <see cref="SlowThreshold"/> ran into the time limit. The hint never switches anything off.
/// </summary>
public static class SpeechCleanupServiceLimits
{
    public const string Language = SpeechRules.German;
    public const int MaxOutputTokens = 512;
    public const double Temperature = 0;
    public const int MaxDictionaryTerms = 40;
    public const int MaxDictionaryChars = 1000;
    public const int HealthTimeoutSeconds = 2;
    public const int MaxAnswerBytes = 64 * 1024;
    public const int SlowWindow = 10;
    public const int SlowThreshold = 5;
}
