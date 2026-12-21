// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core.Http;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Speech.Cleanup;

/// <summary>
/// Talks to the local cleanup service (llama.cpp <c>llama-server</c>) through its named client (no redirects, no proxy, no key, no log
/// lines of its own). The health check is one <c>GET health</c> within <see cref="SpeechCleanupServiceLimits.HealthTimeoutSeconds"/>
/// seconds, the body not read. A completion is one <c>POST v1/chat/completions</c> (system and user message, temperature, the most
/// output tokens, no streaming, prompt cache on, thinking off); its answer is read up to <see cref="SpeechCleanupServiceLimits.MaxAnswerBytes"/>
/// and taken only when the status is a success, the first choice finished with <c>stop</c> and its content is not empty; the token
/// counts of <c>usage</c> go along. Its time limit is the caller's. Only the type of an exception is logged: never the address, the transcript or the answer.
/// </summary>
/// <param name="httpClientFactory">Supplies the client of the cleanup service</param>
/// <param name="logger">Receives the type of a failure</param>
/// <param name="time">Times the health check</param>
public sealed class LocalCleanupClient(IHttpClientFactory httpClientFactory, ILogger<LocalCleanupClient> logger, TimeProvider time)
    : ILocalCleanupClient
{
    public async Task<SpeechCleanupCompletion> CompleteAsync(string serviceUrl, SpeechCleanupRequest request, CancellationToken cancellationToken)
    {
        try
        {
            using var client = httpClientFactory.CreateClient(LocalCleanupContract.HttpClientName);
            var body = new LocalCleanupRequestBody(
                request.Model,
                [
                    new LocalCleanupMessage(LocalCleanupContract.SystemRole, request.SystemText),
                    new LocalCleanupMessage(LocalCleanupContract.UserRole, request.UserText),
                ],
                request.Temperature,
                request.MaxTokens,
                Stream: false,
                CachePrompt: true,
                new LocalCleanupTemplateOptions(EnableThinking: false));
            using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(serviceUrl), LocalCleanupContract.CompletionsRoute))
            {
                Content = JsonContent.Create(body),
            };
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return SpeechCleanupCompletion.Failed;
            }

            var answer = await CappedContentReader.ReadAsync(response.Content, SpeechCleanupServiceLimits.MaxAnswerBytes, cancellationToken);
            return answer is null ? SpeechCleanupCompletion.Failed : Read(answer);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local cleanup service did not answer ({ExceptionType})", exception.GetType().Name);
            return SpeechCleanupCompletion.Failed;
        }
    }

    public async Task<bool> IsReadyAsync(string serviceUrl, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(SpeechCleanupServiceLimits.HealthTimeoutSeconds), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            using var client = httpClientFactory.CreateClient(LocalCleanupContract.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(serviceUrl), LocalCleanupContract.HealthRoute));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("The local cleanup service did not answer the health check ({ExceptionType})", exception.GetType().Name);
            return false;
        }
    }

    private static SpeechCleanupCompletion Read(byte[] answer)
    {
        try
        {
            using var document = JsonDocument.Parse(answer);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(LocalCleanupContract.ChoicesProperty, out var choices)
                || choices.ValueKind != JsonValueKind.Array
                || choices.GetArrayLength() == 0)
            {
                return SpeechCleanupCompletion.Failed;
            }

            var choice = choices[0];
            if (choice.ValueKind != JsonValueKind.Object
                || !choice.TryGetProperty(LocalCleanupContract.FinishReasonProperty, out var finish)
                || finish.ValueKind != JsonValueKind.String
                || finish.GetString() != LocalCleanupContract.CompleteFinishReason
                || !choice.TryGetProperty(LocalCleanupContract.MessageProperty, out var message)
                || message.ValueKind != JsonValueKind.Object
                || !message.TryGetProperty(LocalCleanupContract.ContentProperty, out var content)
                || content.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(content.GetString()))
            {
                return SpeechCleanupCompletion.Failed;
            }

            return new SpeechCleanupCompletion(
                content.GetString(),
                TokenCount(root, LocalCleanupContract.PromptTokensProperty),
                TokenCount(root, LocalCleanupContract.CompletionTokensProperty));
        }
        catch (JsonException)
        {
            return SpeechCleanupCompletion.Failed;
        }
    }

    private static int TokenCount(JsonElement root, string property) =>
        root.TryGetProperty(LocalCleanupContract.UsageProperty, out var usage)
        && usage.ValueKind == JsonValueKind.Object
        && usage.TryGetProperty(property, out var count)
        && count.TryGetInt32(out var value)
        && value > 0
            ? value
            : 0;
}
