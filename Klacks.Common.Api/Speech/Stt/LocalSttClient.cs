// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using Klacks.Common.Api.Core.Http;
using Klacks.Common.Api.Speech.Status;
using Klacks.Common.Api.Speech.Transcription;
using Microsoft.Extensions.Logging;

namespace Klacks.Common.Api.Speech.Stt;

/// <summary>
/// The one class that calls the local speech service (Klacks.Stt), through its named client (no redirects, no log lines of its own),
/// with the configured key of the service, if any (added by <see cref="LocalSttApiKeyHandler"/>), and never any browser header (the
/// service refuses a request that carries an <c>Origin</c>). The health check is one GET of <c>health</c> without reading the body,
/// limited to <see cref="SpeechRules.HealthTimeoutSeconds"/> seconds. A transcription is one multipart POST of <c>v1/audio/transcriptions</c>
/// (the audio, the language, the model) limited to <see cref="SpeechRules.TranscribeTimeoutSeconds"/> seconds, the answer included,
/// and read by <see cref="SpeechAnswerReader"/>; no answer is <see cref="SpeechFailureKind.Unreachable"/>. The list of models is one GET of <c>v1/models</c> limited to
/// <see cref="SpeechRules.ModelsTimeoutSeconds"/> seconds, its answer read up to <see cref="SpeechRules.MaxModelsAnswerBytes"/>; an
/// error status (a redirect included, it is not followed), an unusable answer and no answer give null. Installing a model is not part
/// of the library. A caller that cancels gets the cancellation, not a failure. Only the kind of a failure, a status code or an
/// exception type is logged: never the audio, the address, the key, the answer or an exception text.
/// </summary>
/// <param name="httpClientFactory">Supplies the client of the speech service</param>
/// <param name="logger">Receives the kind of a failure</param>
/// <param name="time">Times the limits of a call</param>
public sealed class LocalSttClient(IHttpClientFactory httpClientFactory, ILogger<LocalSttClient> logger, TimeProvider time)
    : ILocalSttClient, ILocalSpeechModelsClient
{
    public async Task<SpeechFailureKind?> CheckHealthAsync(string serviceUrl, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechRules.HealthTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(serviceUrl), LocalSttContract.HealthRoute));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            return response.IsSuccessStatusCode ? null : SpeechFailureKind.Refused;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local speech service did not answer the health check ({ExceptionType})", exception.GetType().Name);
            return SpeechFailureKind.Unreachable;
        }
    }

    public async Task<SpeechTranscriptionResult> TranscribeAsync(
        string serviceUrl, byte[] wav, string language, string model, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechRules.TranscribeTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            using var content = new MultipartFormDataContent();
            var audio = new ByteArrayContent(wav);
            audio.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
            content.Add(audio, LocalSttContract.FileField, LocalSttContract.FileName);
            content.Add(new StringContent(language), LocalSttContract.LanguageField);
            content.Add(new StringContent(model), LocalSttContract.ModelField);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(serviceUrl), LocalSttContract.TranscriptionsRoute))
            {
                Content = content,
            };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            return await SpeechAnswerReader.ReadAsync(response, linked.Token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local speech service did not answer a transcription ({ExceptionType})", exception.GetType().Name);
            return SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable);
        }
    }

    public async Task<IReadOnlySet<string>?> ListInstalledAsync(string serviceUrl, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechRules.ModelsTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalSttContract.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(serviceUrl), LocalSttContract.ModelsRoute));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("The local speech service refused the list of models ({StatusCode})", (int)response.StatusCode);
                return null;
            }

            var body = await CappedContentReader.ReadAsync(response.Content, SpeechRules.MaxModelsAnswerBytes, linked.Token);
            return body is not null && LocalSpeechModelList.TryReadIds(body, out var ids) ? ids : null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local speech service did not list its models ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }
}
