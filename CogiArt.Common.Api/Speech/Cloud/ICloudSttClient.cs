// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Transcription;

namespace CogiArt.Common.Api.Speech.Cloud;

/// <summary>
/// Has a recording turned into text by the cloud provider of the chosen model, through the client the app hands over.
/// </summary>
public interface ICloudSttClient
{
    /// <param name="providerId">The provider of the chosen model</param>
    /// <param name="model">The recognition model of the provider</param>
    /// <param name="wav">The recording</param>
    /// <param name="language">The spoken language, a two-letter code</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<SpeechTranscriptionResult> TranscribeAsync(
        string providerId, CloudSpeechModel model, byte[] wav, string language, CancellationToken cancellationToken);
}
