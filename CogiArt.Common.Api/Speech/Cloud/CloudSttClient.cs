// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Speech.Cloud;

/// <summary>
/// The one class that calls a cloud recognition: one multipart POST (the audio, the model, the language) to <c>audio/transcriptions</c>
/// below the base address of the client the app hands over (<see cref="ICloudSpeechProviderSource.CreateClientAsync"/>; the app sets
/// the address, the key and every rule about where a recording may go). Never retried and never sent to another provider or to the
/// local service instead. The time limit covers the whole call, the answer included. Every failure is
/// <see cref="SpeechFailureKind.CloudFailed"/>, also a 429, which a provider gives for an empty credit too; no client, or a client
/// without a base address, is <see cref="SpeechFailureKind.CloudKeyMissing"/> and sends nothing. Only the provider id, the status and
/// the kind of a failure are logged: never the audio, the key, the answer or an exception text.
/// </summary>
/// <param name="source">Hands over a client ready to call the provider</param>
/// <param name="logger">Receives the kind of a failure</param>
/// <param name="time">Times the limit of a call</param>
public sealed class CloudSttClient(ICloudSpeechProviderSource source, ILogger<CloudSttClient> logger, TimeProvider time) : ICloudSttClient
{
    private const string Route = "audio/transcriptions";

    public async Task<SpeechTranscriptionResult> TranscribeAsync(
        string providerId, CloudSpeechModel model, byte[] wav, string language, CancellationToken cancellationToken)
    {
        using var client = await source.CreateClientAsync(providerId, cancellationToken);
        if (client?.BaseAddress is not { } address)
        {
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.CloudKeyMissing);
        }

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechRules.TranscribeTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var content = new MultipartFormDataContent();
            var audio = new ByteArrayContent(wav);
            audio.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
            content.Add(audio, LocalSttContract.FileField, LocalSttContract.FileName);
            content.Add(new StringContent(model.ApiModelId), LocalSttContract.ModelField);
            content.Add(new StringContent(language), model.LanguageField);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, Route)) { Content = content };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            var result = await SpeechAnswerReader.ReadAsync(response, linked.Token);
            if (result.Failure is null)
            {
                return result;
            }

            logger.LogWarning("The recognition of provider {ProviderId} answered {StatusCode} ({Kind})", providerId, (int)response.StatusCode, result.Failure);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("The recognition of provider {ProviderId} gave no answer ({ExceptionType})", providerId, exception.GetType().Name);
        }

        return SpeechTranscriptionResult.Failed(SpeechFailureKind.CloudFailed);
    }
}
