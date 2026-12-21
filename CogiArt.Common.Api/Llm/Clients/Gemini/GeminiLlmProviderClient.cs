// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Clients.Shared;
using LLMFunction = CogiArt.Common.Api.Llm.Providers.LLMFunction;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Llm.Clients.Gemini;

public class GeminiLlmProviderClient : BaseHttpLlmProviderClient
{

    private const string StreamEndpoint = ":streamGenerateContent?alt=sse";
    private const string GenerateEndpoint = ":generateContent";
    private const string V1Segment = "/v1/";
    private const string V1BetaSegment = "/v1beta/";
    private const string UnusableEndpointError =
        "The stored endpoint of the Google provider must end in /v1/ or /v1beta/; nothing was sent.";
    private const string ThinkingOnlyModelMarker = "-pro";
    private const string MaxTokensFinishReason = "MAX_TOKENS";
    private static readonly ConcurrentDictionary<string, bool> ModelsRejectingThinkingConfig = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string ToolToken = LLMStreamingTokens.ToolCallPrefix;
    private static readonly string ToolEndToken = LLMStreamingTokens.ToolCallEnd;

    public override string ProviderId => _providerConfig!.ProviderId;

    public override string ProviderName => _providerConfig!.ProviderName;

    public override bool SupportsStreaming => true;

    // The Gemini request this provider builds carries no toolConfig / functionCallingConfig block at all,
    // so a forced tool choice never reaches the API and the model is always free to answer in prose.
    public override ForcedToolChoiceSupport ResolveForcedToolChoiceSupport(LLMProviderRequest request) =>
        ForcedToolChoiceSupport.NotSupported;

    public GeminiLlmProviderClient(HttpClient httpClient, ILogger<GeminiLlmProviderClient> logger, IOptions<CogiArtCommonOptions> options)
        : base(httpClient, logger)
    {
    }

    protected override void ConfigureHttpClient()
    {
        _httpClient.DefaultRequestHeaders.Remove(GoogleApiConstants.ApiKeyHeaderName);
        if (!string.IsNullOrEmpty(_apiKey))
        {
            _httpClient.DefaultRequestHeaders.Add(GoogleApiConstants.ApiKeyHeaderName, _apiKey);
        }
    }

    public override async Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return CreateErrorResponse("Google Gemini provider is not enabled");
        }

        if (IsRequiredApiKeyMissing)
        {
            return CreateErrorResponse("The provider for the selected model is not available.");
        }

        var endpoint = BuildEndpoint(request, GenerateEndpoint);
        if (endpoint is null)
        {
            return CreateErrorResponse(UnusableEndpointError);
        }

        try
        {
            var geminiRequest = new GeminiRequest
            {
                Contents = BuildContents(request),
                GenerationConfig = new GeminiGenerationConfig
                {
                    Temperature = request.Temperature,
                    MaxOutputTokens = request.MaxTokens,
                    ThinkingConfig = BuildThinkingConfig(request),
                    StopSequences = LLMStopSequences.Merge(request.StopSequences)
                },
                Tools = BuildTools(request.AvailableFunctions),
                SystemInstruction = BuildSystemInstruction(request.EffectiveSystemPrompt)
            };

            var geminiResponse = await PostWithThinkingFallbackAsync(endpoint, geminiRequest, request.ModelId, cancellationToken);

            if (geminiResponse?.Candidates == null || !geminiResponse.Candidates.Any())
            {
                _logger.LogError("Gemini response was null or had no candidates ({CandidateCount} candidates)",
                    geminiResponse?.Candidates?.Count ?? 0);
                return CreateErrorResponse("Invalid response from Gemini");
            }

            var candidate = geminiResponse.Candidates[0];
            var reasoningTokens = geminiResponse.UsageMetadata?.ThoughtsTokenCount ?? 0;
            var result = new LLMProviderResponse
            {
                Content = ExtractTextContent(candidate),
                Success = true,
                OutputTruncated = string.Equals(candidate.FinishReason, MaxTokensFinishReason, StringComparison.OrdinalIgnoreCase),
                ReasoningTokens = reasoningTokens,
                Usage = new LLMUsage
                {
                    InputTokens = geminiResponse.UsageMetadata?.PromptTokenCount ?? 0,
                    OutputTokens = geminiResponse.UsageMetadata?.CandidatesTokenCount ?? 0,
                    Cost = CalculateCost(request,
                        geminiResponse.UsageMetadata?.PromptTokenCount ?? 0,
                        geminiResponse.UsageMetadata?.CandidatesTokenCount ?? 0)
                }
            };

            var functionCalls = ExtractFunctionCalls(candidate);
            result.FunctionCalls.AddRange(functionCalls);
            result.ReasoningWithoutContent = reasoningTokens > 0
                && string.IsNullOrEmpty(result.Content)
                && result.FunctionCalls.Count == 0;

            return result;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError("HTTP error processing Gemini request: {ExceptionType}", ex.GetType().Name);
            return CreateErrorResponse($"Gemini API error: {LlmProviderErrorTexts.ForException(ex)}");
        }
        catch (Exception ex)
        {
            _logger.LogError("Error processing Gemini request: {ExceptionType}", ex.GetType().Name);
            return CreateErrorResponse($"Internal error: {LlmProviderErrorTexts.ForException(ex)}");
        }
    }

    /// <summary>
    /// Posts a generateContent request and, when Gemini rejects it with 400 while it carries a thinkingConfig,
    /// resends it once without one. Gemini models differ in which thinking settings they accept
    /// (gemini-3.5-flash-lite rejects thinkingBudget 0 with a generic INVALID_ARGUMENT, its siblings accept
    /// it), and the model's own thinking default is always a valid request. When the resend succeeds, the
    /// model is remembered for this process and later requests (streaming included) omit the thinkingConfig
    /// up front. Any other error propagates.
    /// </summary>
    /// <param name="endpoint">Fully built generateContent endpoint</param>
    /// <param name="geminiRequest">The request; its thinkingConfig is cleared for the retry</param>
    /// <param name="modelId">Model id, for logging</param>
    /// <param name="cancellationToken">Cancels both attempts</param>
    private async Task<GeminiResponse?> PostWithThinkingFallbackAsync(
        string endpoint,
        GeminiRequest geminiRequest,
        string modelId,
        CancellationToken cancellationToken)
    {
        try
        {
            return await PostJsonAsync<GeminiRequest, GeminiResponse>(endpoint, geminiRequest, modelId, cancellationToken);
        }
        catch (LLMProviderHttpException ex) when (ex.StatusCode == HttpStatusCode.BadRequest
            && geminiRequest.GenerationConfig?.ThinkingConfig is not null)
        {
            _logger.LogWarning(
                "Gemini model {ModelId} rejected the thinkingConfig (budget {Budget}); retrying once with the model's default thinking",
                modelId, geminiRequest.GenerationConfig.ThinkingConfig.ThinkingBudget);
            geminiRequest.GenerationConfig.ThinkingConfig = null;
            var response = await PostJsonAsync<GeminiRequest, GeminiResponse>(endpoint, geminiRequest, modelId, cancellationToken);
            ModelsRejectingThinkingConfig[modelId] = true;
            return response;
        }
    }

    public override async IAsyncEnumerable<string> ProcessStreamAsync(
        LLMProviderRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
            throw new InvalidOperationException("Google Gemini provider is not enabled");

        if (IsRequiredApiKeyMissing)
            throw new InvalidOperationException("The provider for the selected model is not available.");

        var endpoint = BuildEndpoint(request, StreamEndpoint) ?? throw new InvalidOperationException(UnusableEndpointError);
        var geminiRequest = new GeminiRequest
        {
            Contents = BuildContents(request),
            GenerationConfig = new GeminiGenerationConfig
            {
                Temperature = request.Temperature,
                MaxOutputTokens = request.MaxTokens,
                ThinkingConfig = BuildThinkingConfig(request),
                StopSequences = LLMStopSequences.Merge(request.StopSequences)
            },
            Tools = BuildTools(request.AvailableFunctions),
            SystemInstruction = BuildSystemInstruction(request.EffectiveSystemPrompt)
        };

        var blockIndex = 0;
        var hasToolCalls = false;

        await foreach (var rawJson in PostStreamAsync(endpoint, geminiRequest, cancellationToken))
        {
            GeminiResponse? frame;
            try
            {
                frame = JsonSerializer.Deserialize<GeminiResponse>(rawJson, GetJsonSerializerOptions());
            }
            catch (JsonException)
            {
                _logger.LogDebug("{Provider} skipped a stream chunk that is not valid JSON", ProviderName);
                continue;
            }

            if (frame?.Candidates == null || frame.Candidates.Count == 0)
                continue;

            var candidate = frame.Candidates[0];
            if (candidate.Content?.Parts == null)
                continue;

            foreach (var part in candidate.Content.Parts)
            {
                if (!string.IsNullOrEmpty(part.Text))
                {
                    yield return part.Text;
                }
                else if (part.FunctionCall != null)
                {
                    var tcJson = JsonSerializer.Serialize(new
                    {
                        toolCall = true,
                        index = blockIndex,
                        name = part.FunctionCall.Name,
                        arguments = JsonSerializer.Serialize(part.FunctionCall.Args ?? new Dictionary<string, object>(), GetJsonSerializerOptions())
                    }, GetJsonSerializerOptions());
                    yield return $"{ToolToken}{tcJson}";
                    blockIndex++;
                    hasToolCalls = true;
                }
            }
        }

        if (hasToolCalls)
            yield return ToolEndToken;
    }

    public override async Task<bool> ValidateApiKeyAsync(string apiKey)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, ModelsPath);
            request.Headers.Add(GoogleApiConstants.ApiKeyHeaderName, apiKey);
            using var response = await _httpClient.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("{Provider} API key validation failed with {ExceptionType}", GetType().Name, ex.GetType().Name);
            return false;
        }
    }

    private const string GeminiModelPrefix = "models/";
    private const string ModelsPath = "models";

    public override async Task<List<LLMModelDiscovery>?> GetAvailableModelsAsync()
    {
        if (IsRequiredApiKeyMissing)
            return null;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_httpClient.BaseAddress!, ModelsPath));
            var response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync();
            var result = System.Text.Json.JsonSerializer.Deserialize<GeminiModelsResponse>(
                json, GetJsonSerializerOptions());

            return result?.Models
                .Where(m => !string.IsNullOrWhiteSpace(m.Name))
                .Select(m =>
                {
                    var apiId = m.Name.StartsWith(GeminiModelPrefix, StringComparison.OrdinalIgnoreCase)
                        ? m.Name[GeminiModelPrefix.Length..]
                        : m.Name;
                    return new LLMModelDiscovery(apiId, m.DisplayName ?? apiId);
                })
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Failed to fetch models from Gemini with {ExceptionType}", ex.GetType().Name);
            return null;
        }
    }

    /// <summary>
    /// The endpoint of a generate or stream request, always below the stored endpoint (the HTTP client's base address), never another
    /// host. A request with tools or a system prompt needs the v1beta API: a stored endpoint ending in "/v1/" gets that last segment
    /// replaced by "/v1beta/" (host and path prefix kept), one ending in "/v1beta/" is used as it is. Null, so that nothing is sent, when
    /// no endpoint is stored or it ends in neither segment.
    /// </summary>
    /// <param name="request">The request; its tools and system prompt decide the API version</param>
    /// <param name="action">The method suffix (generate or stream)</param>
    private string? BuildEndpoint(LLMProviderRequest request, string action)
    {
        var stored = _httpClient.BaseAddress?.AbsoluteUri;
        if (stored is null)
        {
            return null;
        }

        var needsBeta = request.AvailableFunctions.Any() || !string.IsNullOrEmpty(request.EffectiveSystemPrompt);
        var isV1 = stored.EndsWith(V1Segment, StringComparison.OrdinalIgnoreCase);
        string? baseUrl = stored.EndsWith(V1BetaSegment, StringComparison.OrdinalIgnoreCase) || (isV1 && !needsBeta)
            ? stored
            : isV1 ? stored[..^V1Segment.Length] + V1BetaSegment : null;
        return baseUrl is null ? null : $"{baseUrl}{GeminiModelPrefix}{request.ModelId}{action}";
    }

    private List<GeminiContent> BuildContents(LLMProviderRequest request)
    {
        var contents = new List<GeminiContent>();

        foreach (var msg in request.ConversationHistory)
        {
            if (msg.Role != "system")
            {
                contents.Add(new GeminiContent
                {
                    Role = msg.Role == "assistant" ? "model" : "user",
                    Parts = new[] { new GeminiPart { Text = msg.Content } }
                });
            }
        }

        var lastTurnParts = new List<GeminiPart> { new() { Text = request.Message } };
        if (request.ImagePng is { Length: > 0 })
        {
            lastTurnParts.Add(new GeminiPart
            {
                InlineData = new GeminiInlineData(
                    MimeType: "image/png",
                    Data: Convert.ToBase64String(request.ImagePng)),
            });
        }

        contents.Add(new GeminiContent
        {
            Role = "user",
            Parts = lastTurnParts.ToArray(),
        });

        return contents;
    }

    private string ExtractTextContent(GeminiCandidate candidate)
    {
        if (candidate.Content?.Parts == null)
            return string.Empty;

        var textParts = candidate.Content.Parts
            .Where(p => !string.IsNullOrEmpty(p.Text))
            .Select(p => p.Text!);

        return string.Join("\n", textParts);
    }

    private List<LLMFunctionCall> ExtractFunctionCalls(GeminiCandidate candidate)
    {
        var functionCalls = new List<LLMFunctionCall>();

        if (candidate.Content?.Parts != null)
        {
            foreach (var part in candidate.Content.Parts)
            {
                if (part.FunctionCall != null)
                {
                    functionCalls.Add(new LLMFunctionCall
                    {
                        FunctionName = part.FunctionCall.Name,
                        Parameters = part.FunctionCall.Args ?? new Dictionary<string, object>()
                    });
                }
            }
        }

        return functionCalls;
    }

    private List<GeminiTool>? BuildTools(List<LLMFunction> availableFunctions)
    {
        if (availableFunctions == null || !availableFunctions.Any())
        {
            return null;
        }

        var functionDeclarations = availableFunctions.Select(func => new GeminiFunctionDeclaration
        {
            Name = func.Name,
            Description = func.Description,
            Parameters = new GeminiFunctionParameters
            {
                Type = "object",
                Properties = func.Parameters,
                Required = func.RequiredParameters.Any() ? func.RequiredParameters : null
            }
        }).ToList();

        return new List<GeminiTool>
        {
            new GeminiTool { FunctionDeclarations = functionDeclarations }
        };
    }

    private GeminiContent? BuildSystemInstruction(string? systemPrompt)
    {
        if (string.IsNullOrEmpty(systemPrompt))
        {
            return null;
        }

        return new GeminiContent
        {
            Parts = new[] { new GeminiPart { Text = systemPrompt } }
        };
    }

    /// <summary>
    /// The thinkingConfig of a request, or null to leave the model's default thinking in place. A budget of
    /// ThinkingBudgetConstants.Disabled is not sent to the Pro models: they cannot switch thinking off (2.5 Pro
    /// rejects a zero budget, 3.1 Pro offers no minimal level), so the field is left out for them instead of
    /// risking a rejected request. Every other model keeps receiving the zero budget it always got - leaving
    /// it out there would turn thinking back on for callers with a tight output cap (the speech ping allows
    /// 30 tokens), which thinking and answer share. Any other budget is passed through unchanged. Models that
    /// already rejected a thinkingConfig in this process get none.
    /// </summary>
    /// <param name="request">The request about to be sent; its ModelId and ThinkingBudgetTokens are read</param>
    private static GeminiThinkingConfig? BuildThinkingConfig(LLMProviderRequest request)
    {
        if (request.ThinkingBudgetTokens is not { } budget || ModelsRejectingThinkingConfig.ContainsKey(request.ModelId))
        {
            return null;
        }

        var disabledButUnsupported = budget == ThinkingBudgetConstants.Disabled
            && request.ModelId.Contains(ThinkingOnlyModelMarker, StringComparison.OrdinalIgnoreCase);
        return disabledButUnsupported ? null : new GeminiThinkingConfig { ThinkingBudget = budget };
    }
}