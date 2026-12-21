// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Transcription;

namespace CogiArt.Common.Api.Speech.Stt;

/// <summary>
/// Talks to the owner's local speech service (Klacks.Stt). Never throws for a failure of the service or the network; the failure is
/// part of the result. Never keeps, stores or logs the audio.
/// </summary>
public interface ILocalSttClient
{
    /// <summary>
    /// Asks the <c>health</c> route below the service address.
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <returns>Null when the service answered success; otherwise <see cref="SpeechFailureKind.Unreachable"/> (no answer) or
    /// <see cref="SpeechFailureKind.Refused"/> (any other answer)</returns>
    Task<SpeechFailureKind?> CheckHealthAsync(string serviceUrl, CancellationToken cancellationToken);

    /// <summary>
    /// Sends one recording to the transcription route below the service address.
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <param name="wav">The recording</param>
    /// <param name="language">The spoken language, a two-letter code</param>
    /// <param name="model">The recognition model the service uses for this request</param>
    /// <returns>The text, or the kind of failure</returns>
    Task<SpeechTranscriptionResult> TranscribeAsync(string serviceUrl, byte[] wav, string language, string model, CancellationToken cancellationToken);
}
