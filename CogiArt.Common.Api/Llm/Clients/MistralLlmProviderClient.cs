// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// LLM provider for Mistral AI API (OpenAI-compatible tools format).
/// </summary>

using System.Runtime.CompilerServices;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Clients.Shared;
using LLMFunction = CogiArt.Common.Api.Llm.Providers.LLMFunction;
using LLMModelDiscovery = CogiArt.Common.Api.Llm.Providers.LLMModelDiscovery;

using Microsoft.Extensions.Logging;

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Llm.Clients;

public class MistralLlmProviderClient : BaseHttpLlmProviderClient
{
    public override string ProviderId => _providerConfig!.ProviderId;

    public override string ProviderName => _providerConfig!.ProviderName;

    public override bool SupportsStreaming => true;

    // Both request builders hardcode tool_choice to "auto" and never read request.ToolChoice, so a
    // forced tool call is dropped before it leaves this process.
    public override ForcedToolChoiceSupport ResolveForcedToolChoiceSupport(LLMProviderRequest request) =>
        ForcedToolChoiceSupport.NotSupported;

    public MistralLlmProviderClient(HttpClient httpClient, ILogger<MistralLlmProviderClient> logger, IOptions<CogiArtCommonOptions> options)
        : base(httpClient, logger)
    {
    }

    public override async Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return CreateErrorResponse($"{ProviderName} provider is not enabled");
        }

        if (IsRequiredApiKeyMissing)
        {
            return CreateErrorResponse("The provider for the selected model is not available.");
        }

        try
        {
            var mistralRequest = new OpenAIToolsRequest
            {
                Model = request.ModelId,
                Messages = BuildMessages(request),
                Temperature = request.Temperature,
                MaxTokens = request.MaxTokens,
                Tools = BuildTools(request.AvailableFunctions),
                ToolChoice = request.AvailableFunctions.Any() ? "auto" : null,
                Stop = LLMStopSequences.Merge(request.StopSequences)
            };

            var endpoint = "chat/completions";
            var mistralResponse = await PostJsonAsync<OpenAIToolsRequest, OpenAIResponse>(endpoint, mistralRequest, request.ModelId, cancellationToken);

            if (mistralResponse?.Choices == null || !mistralResponse.Choices.Any())
            {
                return CreateErrorResponse($"Invalid response from {ProviderName}");
            }

            var choice = mistralResponse.Choices.First();
            var result = new LLMProviderResponse
            {
                Content = choice.Message?.GetContentString() ?? string.Empty,
                Success = true,
                OutputTruncated = ProviderFinishReasons.IsOpenAiTruncation(choice.FinishReason),
                Usage = new LLMUsage
                {
                    InputTokens = mistralResponse.Usage?.PromptTokens ?? 0,
                    OutputTokens = mistralResponse.Usage?.CompletionTokens ?? 0,
                    Cost = CalculateCost(request,
                        mistralResponse.Usage?.PromptTokens ?? 0,
                        mistralResponse.Usage?.CompletionTokens ?? 0)
                }
            };

            if (choice.Message?.ToolCalls != null && choice.Message.ToolCalls.Any())
            {
                foreach (var toolCall in choice.Message.ToolCalls)
                {
                    if (toolCall.Function != null)
                    {
                        result.FunctionCalls.Add(new LLMFunctionCall
                        {
                            FunctionName = toolCall.Function.Name,
                            Parameters = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(
                                toolCall.Function.Arguments,
                                GetJsonSerializerOptions()
                            ) ?? new Dictionary<string, object>()
                        });
                    }
                }
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError("Error processing {Provider} request: {ExceptionType}", ProviderName, ex.GetType().Name);
            return CreateErrorResponse($"Internal error processing request: {LlmProviderErrorTexts.ForException(ex)}");
        }
    }

    public override async IAsyncEnumerable<string> ProcessStreamAsync(
        LLMProviderRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            throw new InvalidOperationException($"{ProviderName} provider is not enabled");
        }

        if (IsRequiredApiKeyMissing)
        {
            throw new InvalidOperationException("The provider for the selected model is not available.");
        }

        var mistralRequest = new OpenAIToolsRequest
        {
            Model = request.ModelId,
            Messages = BuildMessages(request),
            Temperature = request.Temperature,
            MaxTokens = request.MaxTokens,
            Tools = BuildTools(request.AvailableFunctions),
            ToolChoice = request.AvailableFunctions.Any() ? "auto" : null,
            Stream = true,
            Stop = LLMStopSequences.Merge(request.StopSequences)
        };

        var endpoint = "chat/completions";

        await foreach (var rawJson in PostStreamAsync(endpoint, mistralRequest, cancellationToken))
        {
            OpenAIStreamChunk? chunk;
            try
            {
                chunk = JsonSerializer.Deserialize<OpenAIStreamChunk>(rawJson, GetJsonSerializerOptions());
            }
            catch (JsonException)
            {
                _logger.LogDebug("{Provider} skipped a stream chunk that is not valid JSON", ProviderName);
                continue;
            }

            if (chunk?.Choices == null || chunk.Choices.Count == 0)
            {
                continue;
            }

            var choice = chunk.Choices[0];
            var delta = choice.Delta;

            if (delta?.Content != null)
            {
                yield return delta.Content;
            }

            if (delta?.ToolCalls != null)
            {
                foreach (var tc in delta.ToolCalls)
                {
                    var tcJson = JsonSerializer.Serialize(new
                    {
                        toolCall = true,
                        index = tc.Index,
                        name = tc.Function?.Name,
                        arguments = tc.Function?.Arguments
                    }, GetJsonSerializerOptions());
                    yield return $"{LLMStreamingTokens.ToolCallPrefix}{tcJson}";
                }
            }

            if (choice.FinishReason == "tool_calls")
            {
                yield return LLMStreamingTokens.ToolCallEnd;
            }
        }
    }

    public override async Task<bool> ValidateApiKeyAsync(string apiKey)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_httpClient.BaseAddress!, "models"));
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(LlmAuthSchemes.Bearer, apiKey);

            var response = await _httpClient.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("{Provider} API key validation failed with {ExceptionType}", GetType().Name, ex.GetType().Name);
            return false;
        }
    }

    public override Task<List<LLMModelDiscovery>?> GetAvailableModelsAsync() => GetModelsFromOpenAIApiAsync();

    private List<OpenAIMessage> BuildMessages(LLMProviderRequest request)
    {
        var messages = new List<OpenAIMessage>();

        if (!string.IsNullOrEmpty(request.EffectiveSystemPrompt))
        {
            messages.Add(new OpenAIMessage { Role = "system", Content = request.EffectiveSystemPrompt });
        }

        foreach (var msg in request.ConversationHistory)
        {
            messages.Add(new OpenAIMessage { Role = msg.Role, Content = msg.Content });
        }

        messages.Add(OpenAIUserMessageFactory.Create(request.Message, request.ImagePng));

        return messages;
    }

    private List<OpenAITool>? BuildTools(List<LLMFunction> functions)
    {
        if (!functions.Any())
        {
            return null;
        }

        return functions.Select(f => new OpenAITool
        {
            Type = "function",
            Function = new OpenAIToolFunction
            {
                Name = f.Name,
                Description = f.Description,
                Parameters = new OpenAIToolFunctionParameters
                {
                    Type = "object",
                    Properties = f.Parameters,
                    Required = f.RequiredParameters.Any() ? f.RequiredParameters : null
                }
            }
        }).ToList();
    }
}
