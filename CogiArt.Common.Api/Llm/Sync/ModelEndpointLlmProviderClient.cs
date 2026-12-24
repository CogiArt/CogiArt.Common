// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Core.Outbound;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Llm.Sync;

/// <summary>
/// Talks to a stored provider for the model update through the provider's own client (<see cref="LlmProviderFactory.CreateProvider"/>),
/// so each provider is asked with its own key headers, and only at its stored endpoint (the HTTP client's base address). The HTTP client
/// (<see cref="LlmHttpClientNames.Sync"/>) follows no redirect, caps a buffered answer at <see cref="LlmHttpClientLimits.SyncMaxAnswerBytes"/>
/// and gives up after <see cref="LlmHttpClientLimits.SyncTimeoutSeconds"/>; by default the library refuses no destination (a local
/// Ollama must work), only the opt-in outbound address guard (<see cref="KcOutboundAddressGuard"/>) or the app's
/// <see cref="ILlmHttpClientCustomizer"/> may.
/// The list: one GET of "models" below the endpoint (Anthropic with <c>?limit=1000</c>, Google with <c>?pageSize=1000</c>, the largest
/// page each allows; other providers without a query, which an OpenAI-compatible host might refuse); one page only, so an answer with
/// <c>has_more: true</c>, a non-empty <c>nextPageToken</c> or <c>next_page_token</c> is marked incomplete; read at most <see cref="LlmHttpClientLimits.SyncMaxAnswerBytes"/>; OpenAI and Anthropic shape
/// (<c>data[].id</c> with <c>name</c> or <c>display_name</c>) and Gemini shape (<c>models[].name</c> without the "models/" prefix, with
/// <c>displayName</c>). A key that cannot be decrypted is <see cref="ModelListOutcome.NoKey"/> and nothing is sent; no answer (refused,
/// timed out) is Unreachable, an address the library's outbound address guard refused (<see cref="KcOutboundAddressRefusedException"/>) is
/// <see cref="ModelListOutcome.AddressNotAllowed"/> (a test call <see cref="ModelTestErrorKind.AddressNotAllowed"/>), and a destination the app's customizer refused (<see cref="ILlmHttpClientCustomizer.IsRefusedDestination"/>) is
/// <see cref="ModelListOutcome.DestinationNotApproved"/>; 401 and 403 are <see cref="ModelListOutcome.KeyRejected"/> (the provider refused the key); any other
/// answer than a readable 2xx list is ProviderError.
/// The test call: the fixed prompt "Reply with ok", no system prompt, no history, at most 5 output tokens, temperature 0, at most
/// <see cref="LlmModelSyncLimits.TestTimeoutSeconds"/> seconds. It is classified from the status the <see cref="ResponseObservingHandler"/> saw, never from the
/// provider's text: 401 and 403 Unauthorized, 429 RateLimited, another non-2xx status Other, a 2xx answer the client could not read
/// BadAnswer, no answer Unreachable, the time limit Timeout. Only exception types are logged. Token counts are added with
/// <see cref="TokenCount"/> (cache tokens as input, reasoning tokens as output). A call that was sent and may have been billed but
/// reports no usage (Timeout, BadAnswer, or an exception after a 2xx answer) counts the estimate of <see cref="LlmModelSyncLimits"/>;
/// a refused call (a non-2xx status, no answer) counts 0.
/// </summary>
/// <param name="httpClientFactory">Supplies the model update client</param>
/// <param name="providers">Builds the client of a stored provider with its decrypted key</param>
/// <param name="customizer">Tells which failure of a list request is the app's refusal of the destination</param>
/// <param name="logger">Receives the kind of a failure</param>
public sealed class ModelEndpointLlmProviderClient(
    IHttpClientFactory httpClientFactory,
    LlmProviderFactory providers,
    ILlmHttpClientCustomizer customizer,
    ILogger<ModelEndpointLlmProviderClient> logger) : ILlmModelEndpointClient
{

    private const string ModelsPath = "models";
    private const string AnthropicPageQuery = "?limit=";
    private const string GeminiPageQuery = "?pageSize=";
    private const string HasMoreProperty = "has_more";
    private const string GeminiNextPageProperty = "nextPageToken";
    private const string NextPageProperty = "next_page_token";
    private const string DataProperty = "data";
    private const string ModelsProperty = "models";
    private const string IdProperty = "id";
    private const string NameProperty = "name";
    private const string DisplayNameProperty = "display_name";
    private const string GeminiDisplayNameProperty = "displayName";
    private const string GeminiModelPrefix = "models/";
    private const int SuccessStatusMin = 200;
    private const int SuccessStatusMax = 299;

    internal TimeSpan TestTimeout { get; set; } = TimeSpan.FromSeconds(LlmModelSyncLimits.TestTimeoutSeconds);

    public async Task<ModelList> ListModelsAsync(LlmProviderSetting provider, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(LlmHttpClientNames.Sync);
        if (await providers.CreateProviderAsync(provider, client, cancellationToken) is null || client.BaseAddress is null)
        {
            var resting = await providers.IsRestingAsync(provider, cancellationToken);
            return new ModelList(resting ? ModelListOutcome.ProviderResting : ModelListOutcome.NoKey, []);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(LlmHttpClientLimits.SyncTimeoutSeconds));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(client.BaseAddress, ListPath(provider.ProviderId)));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("The model list of provider {ProviderId} answered {StatusCode}", provider.ProviderId, (int)response.StatusCode);
                var refused = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;
                return new ModelList(refused ? ModelListOutcome.KeyRejected : ModelListOutcome.ProviderError, []);
            }

            var body = await CappedContentReader.ReadAsync(response.Content, LlmHttpClientLimits.SyncMaxAnswerBytes, timeout.Token);
            return (body is null ? null : Parse(body)) ?? new ModelList(ModelListOutcome.ProviderError, []);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("The model list of provider {ProviderId} could not be read ({ExceptionType})", provider.ProviderId, exception.GetType().Name);
            return new ModelList(ListFailureOutcome(exception), []);
        }
    }

    public async Task<ModelTestOutcome> TestModelAsync(LlmProviderSetting provider, string apiModelId, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(LlmHttpClientNames.Sync);
        var llm = await providers.CreateProviderAsync(provider, client, cancellationToken);
        if (llm is null)
        {
            var resting = await providers.IsRestingAsync(provider, cancellationToken);
            return new ModelTestOutcome(false, resting ? ModelTestErrorKind.ProviderResting : ModelTestErrorKind.Unauthorized, 0, 0, 0);
        }

        var observation = new ResponseObservation();
        var stopwatch = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TestTimeout);
        ResponseObservingHandler.Current.Value = observation;
        try
        {
            var response = await llm.ProcessAsync(TestRequest(apiModelId), timeout.Token).WaitAsync(TestTimeout, cancellationToken);
            return Classify(response, observation, stopwatch, timeout.IsCancellationRequested);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The test call of a model of provider {ProviderId} failed ({ExceptionType})", provider.ProviderId, exception.GetType().Name);
            var timedOut = exception is TimeoutException or OperationCanceledException || timeout.IsCancellationRequested;
            var kind = timedOut ? ModelTestErrorKind.Timeout : KindWithoutAnswer(observation);
            return timedOut || observation.StatusCode is { } status && (int)status is >= SuccessStatusMin and <= SuccessStatusMax
                ? Estimated(kind, stopwatch)
                : new ModelTestOutcome(false, kind, Elapsed(stopwatch), 0, 0);
        }
        finally
        {
            ResponseObservingHandler.Current.Value = null;
        }
    }

    private static LLMProviderRequest TestRequest(string apiModelId) => new()
    {
        ModelId = apiModelId,
        Message = LlmModelSyncLimits.TestPrompt,
        MaxTokens = LlmModelSyncLimits.TestMaxOutputTokens,
        Temperature = 0,
    };

    private static ModelTestOutcome Classify(
        LLMProviderResponse response, ResponseObservation observation, Stopwatch stopwatch, bool timedOut)
    {
        var inputTokens = TokenCount.Sum(
            response.Usage.InputTokens, response.Usage.CacheCreationInputTokens, response.Usage.CacheReadInputTokens);
        var outputTokens = TokenCount.Sum(response.Usage.OutputTokens, response.ReasoningTokens);
        var kind = observation.StatusCode switch
        {
            _ when timedOut || observation.Cancelled => ModelTestErrorKind.Timeout,
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => ModelTestErrorKind.Unauthorized,
            HttpStatusCode.TooManyRequests => ModelTestErrorKind.RateLimited,
            { } status when (int)status is < SuccessStatusMin or > SuccessStatusMax => ModelTestErrorKind.Other,
            { } => response.Success ? (ModelTestErrorKind?)null : ModelTestErrorKind.BadAnswer,
            null => response.Success ? null : KindWithoutAnswer(observation),
        };
        return kind is ModelTestErrorKind.Timeout or ModelTestErrorKind.BadAnswer && inputTokens == 0 && outputTokens == 0
            ? Estimated(kind.Value, stopwatch)
            : new ModelTestOutcome(kind is null, kind, Elapsed(stopwatch), inputTokens, outputTokens);
    }

    private static ModelTestOutcome Estimated(ModelTestErrorKind kind, Stopwatch stopwatch) =>
        new(false, kind, Elapsed(stopwatch), LlmModelSyncLimits.EstimatedTestInputTokens, LlmModelSyncLimits.TestMaxOutputTokens);

    private ModelListOutcome ListFailureOutcome(Exception exception) =>
        KcOutboundAddressRefusedException.IsIn(exception) ? ModelListOutcome.AddressNotAllowed
        : customizer.IsRefusedDestination(exception) ? ModelListOutcome.DestinationNotApproved
        : ModelListOutcome.Unreachable;

    private static ModelTestErrorKind KindWithoutAnswer(ResponseObservation observation) => observation switch
    {
        { AddressRefused: true } => ModelTestErrorKind.AddressNotAllowed,
        { Blocked: true } => ModelTestErrorKind.DestinationNotApproved,
        { Failed: true } => ModelTestErrorKind.Unreachable,
        _ => ModelTestErrorKind.Other,
    };

    private static int Elapsed(Stopwatch stopwatch) => (int)Math.Min(int.MaxValue, stopwatch.ElapsedMilliseconds);

    private static string ListPath(string providerId)
    {
        if (string.Equals(providerId, LlmProviderIds.Anthropic, StringComparison.OrdinalIgnoreCase))
        {
            return $"{ModelsPath}{AnthropicPageQuery}{LlmModelSyncLimits.LargestListPage}";
        }

        return string.Equals(providerId, LlmProviderIds.Google, StringComparison.OrdinalIgnoreCase)
            ? $"{ModelsPath}{GeminiPageQuery}{LlmModelSyncLimits.LargestListPage}"
            : ModelsPath;
    }

    private static ModelList? Parse(byte[] body)
    {
        try
        {
            using var document = JsonDocument.Parse(body.AsMemory(CappedContentReader.SkipBom(body)));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            List<DiscoveredModel>? entries = null;
            if (root.TryGetProperty(DataProperty, out var data) && data.ValueKind == JsonValueKind.Array)
            {
                entries = Entries(data, IdProperty, string.Empty, NameProperty, DisplayNameProperty);
            }
            else if (root.TryGetProperty(ModelsProperty, out var models) && models.ValueKind == JsonValueKind.Array)
            {
                entries = Entries(models, NameProperty, GeminiModelPrefix, GeminiDisplayNameProperty, GeminiDisplayNameProperty);
            }

            return entries is null ? null : new ModelList(ModelListOutcome.Listed, entries, SignalsMorePages(root));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static List<DiscoveredModel> Entries(JsonElement array, string idProperty, string idPrefix, string nameProperty, string otherNameProperty)
    {
        var entries = new List<DiscoveredModel>();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || Text(item, idProperty) is not { } id)
            {
                continue;
            }

            var apiModelId = idPrefix.Length > 0 && id.StartsWith(idPrefix, StringComparison.OrdinalIgnoreCase) ? id[idPrefix.Length..] : id;
            entries.Add(new DiscoveredModel(apiModelId, Text(item, nameProperty) ?? Text(item, otherNameProperty)));
        }

        return entries;
    }

    private static bool SignalsMorePages(JsonElement root) =>
        (root.TryGetProperty(HasMoreProperty, out var hasMore) && hasMore.ValueKind == JsonValueKind.True)
        || !string.IsNullOrEmpty(Text(root, GeminiNextPageProperty))
        || !string.IsNullOrEmpty(Text(root, NextPageProperty));

    private static string? Text(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
