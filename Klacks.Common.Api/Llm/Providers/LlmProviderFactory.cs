// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Common.Api.Llm.Clients;
using Klacks.Common.Api.Llm.Clients.Anthropic;
using Klacks.Common.Api.Llm.Clients.Gemini;
using Klacks.Common.Api.Llm.Secrets;
using Klacks.Common.Api.Llm.Settings;
using Klacks.Common.Api.Llm.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Klacks.Common.Api.Llm.Providers;

/// <summary>
/// Builds the provider of the default model, or of the model chosen for a task, from the stored LLM settings. Ollama and every other
/// provider id use the OpenAI-compatible client against the stored base URL. A task whose chosen model is off, whose provider is off,
/// lacks its key or holds a key that no longer opens falls back to the default model; its row stays.
/// </summary>
/// <param name="serviceProvider">Supplies logger and options for the provider constructor</param>
/// <param name="httpClientFactory">Supplies the HTTP client the provider talks through</param>
/// <param name="settings">Stored providers and models</param>
/// <param name="taskModels">The model chosen per task</param>
/// <param name="registry">The tasks the app declared</param>
/// <param name="endpointPolicy">Decides whether a stored model and provider are usable</param>
/// <param name="protector">Decrypts the stored API key</param>
/// <param name="logger">Receives the error when a stored key cannot be decrypted</param>
public sealed class LlmProviderFactory(
    IServiceProvider serviceProvider,
    IHttpClientFactory httpClientFactory,
    ILlmSettingsRepository settings,
    ILlmTaskModelRepository taskModels,
    LlmTaskRegistry registry,
    LlmEndpointPolicy endpointPolicy,
    ISecretProtector protector,
    ILogger<LlmProviderFactory> logger) : ILlmProviderFactory
{
    public const string UndeclaredTaskMessage = "The task is not declared by the app.";

    private static readonly Dictionary<string, Type> ProviderTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [LlmProviderIds.OpenAi] = typeof(OpenAiLlmProviderClient),
        [LlmProviderIds.Anthropic] = typeof(AnthropicLlmProviderClient),
        [LlmProviderIds.Google] = typeof(GeminiLlmProviderClient),
        [LlmProviderIds.Mistral] = typeof(MistralLlmProviderClient),
        [LlmProviderIds.DeepSeek] = typeof(DeepSeekLlmProviderClient),
    };

    public async Task<ConfiguredLlm?> ResolveDefaultAsync(CancellationToken cancellationToken)
    {
        var model = await settings.FindDefaultModelAsync(cancellationToken);
        return model is null ? null : await ConfigureAsync(model, cancellationToken);
    }

    public async Task<ConfiguredLlm?> ResolveForTaskAsync(string taskKey, CancellationToken cancellationToken)
    {
        if (!registry.IsDeclared(taskKey))
        {
            throw new ArgumentException(UndeclaredTaskMessage, nameof(taskKey));
        }

        var model = await taskModels.FindModelOfTaskAsync(taskKey, cancellationToken);
        if (model is not null)
        {
            var configured = await ConfigureAsync(model, cancellationToken);
            if (configured is not null)
            {
                return configured;
            }

            logger.LogInformation("The model chosen for task {TaskKey} is not usable; the default model answers", taskKey);
        }

        return await ResolveDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Builds the client of a stored provider on the given HTTP client and configures it with its decrypted key and endpoint; the HTTP
    /// client then carries the provider's base address and key headers. Returns null when the stored key cannot be decrypted.
    /// </summary>
    /// <param name="stored">The stored provider</param>
    /// <param name="httpClient">The HTTP client the provider talks through</param>
    public ILLMProvider? CreateProvider(LlmProviderSetting stored, HttpClient httpClient)
    {
        if (!TryUnprotectApiKey(stored, out var apiKey))
        {
            return null;
        }

        var providerType = ProviderTypes.GetValueOrDefault(stored.ProviderId, typeof(GenericOpenAiCompatibleLlmProviderClient));
        var provider = (ILLMProvider)ActivatorUtilities.CreateInstance(serviceProvider, providerType, httpClient);
        provider.Configure(new LLMProvider
        {
            ProviderId = stored.ProviderId,
            ProviderName = stored.ProviderName,
            ApiKey = apiKey,
            BaseUrl = stored.BaseUrl,
            ApiVersion = stored.ApiVersion,
            IsEnabled = true,
            RequiresApiKey = stored.RequiresApiKey,
        });
        return provider;
    }

    private async Task<ConfiguredLlm?> ConfigureAsync(LlmModelSetting model, CancellationToken cancellationToken)
    {
        var stored = await settings.FindProviderAsync(model.ProviderId, cancellationToken);
        if (stored is null || !endpointPolicy.IsUsable(model, stored))
        {
            return null;
        }

        var provider = CreateProvider(stored, httpClientFactory.CreateClient(LlmHttpClientNames.Llm));
        return provider is null
            ? null
            : new ConfiguredLlm(provider, model.ApiModelId, provider is GenericOpenAiCompatibleLlmProviderClient ? stored.BaseUrl : null);
    }

    private bool TryUnprotectApiKey(LlmProviderSetting stored, out string? apiKey)
    {
        apiKey = null;
        if (string.IsNullOrEmpty(stored.ProtectedApiKey))
        {
            return true;
        }

        try
        {
            apiKey = protector.Unprotect(stored.ProtectedApiKey);
            return true;
        }
        catch (CryptographicException exception)
        {
            logger.LogError(
                "The stored API key of provider {ProviderId} cannot be decrypted ({ExceptionType}); enter the key again",
                stored.ProviderId, exception.GetType().Name);
            return false;
        }
    }
}