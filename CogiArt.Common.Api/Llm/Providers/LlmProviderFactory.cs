// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Clients.Anthropic;
using CogiArt.Common.Api.Llm.Clients.Gemini;
using CogiArt.Common.Api.Llm.Masking;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Llm.Usage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Llm.Providers;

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
/// <param name="usability">Decides whether a stored model can answer and decrypts its provider's key</param>
/// <param name="logger">Receives the note when a task's model is passed over</param>
/// <param name="rest">Says which providers are held back; no client is built for one, and no other model stands in for a task's</param>
/// <param name="recorder">Counts the calls of every client handed out; null when the app does not count</param>
/// <param name="time">Gives the calendar date of a counted call in the app's time zone</param>
/// <param name="maskValues">The app's own values to replace on the way to a model that is not local; null when the app does not mask</param>
public sealed class LlmProviderFactory(
    IServiceProvider serviceProvider,
    IHttpClientFactory httpClientFactory,
    ILlmSettingsRepository settings,
    ILlmTaskModelRepository taskModels,
    LlmTaskRegistry registry,
    LlmModelUsability usability,
    ILogger<LlmProviderFactory> logger,
    ILlmProviderRest rest,
    ILlmCallRecorder? recorder = null,
    TimeProvider? time = null,
    ILlmMaskValueSource? maskValues = null) : ILlmProviderFactory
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

            // A provider that rests is not replaced: the task's texts would go to another service than the owner chose.
            if (await settings.FindProviderAsync(model.ProviderId, cancellationToken) is { } chosen
                && await rest.IsRestingAsync(chosen, cancellationToken))
            {
                return null;
            }

            logger.LogInformation("The model chosen for task {TaskKey} is not usable", taskKey);
        }

        return registry.FallsBackToDefault(taskKey) ? await ResolveDefaultAsync(cancellationToken) : null;
    }

    /// <summary>True while the provider is held back until the owner confirms its address.</summary>
    public Task<bool> IsRestingAsync(LlmProviderSetting stored, CancellationToken cancellationToken) =>
        rest.IsRestingAsync(stored, cancellationToken);

    /// <summary>
    /// Builds the client of a stored provider on the given HTTP client and configures it with its decrypted key and endpoint; the HTTP
    /// client then carries the provider's base address and key headers. Returns null when the stored key cannot be decrypted or the
    /// provider rests.
    /// </summary>
    /// <param name="stored">The stored provider</param>
    /// <param name="httpClient">The HTTP client the provider talks through</param>
    /// <param name="cancellationToken">Cancels the reads</param>
    public async Task<ILLMProvider?> CreateProviderAsync(
        LlmProviderSetting stored, HttpClient httpClient, CancellationToken cancellationToken) =>
        !await rest.IsRestingAsync(stored, cancellationToken) && usability.TryOpenKey(stored, out var apiKey)
            ? Counted(Build(stored, apiKey, httpClient))
            : null;

    private async Task<ConfiguredLlm?> ConfigureAsync(LlmModelSetting model, CancellationToken cancellationToken)
    {
        var stored = await settings.FindProviderAsync(model.ProviderId, cancellationToken);
        if (!usability.TryOpen(model, stored, out var apiKey) || await rest.IsRestingAsync(stored!, cancellationToken))
        {
            return null;
        }

        var provider = Build(stored!, apiKey, httpClientFactory.CreateClient(LlmHttpClientNames.Llm));
        var localCandidate = provider is GenericOpenAiCompatibleLlmProviderClient ? stored!.BaseUrl : null;
        var counted = Counted(provider);
        var masks = maskValues is not null && !LlmLocalModelRule.IsLocal(localCandidate, model.ApiModelId);
        return new ConfiguredLlm(
            masks ? new MaskingLlmProvider(counted, maskValues!, serviceProvider.GetService<IHouseMaskValues>()) : counted,
            model.ApiModelId,
            localCandidate,
            stored!.ProviderName,
            stored!.BaseUrl,
            masks);
    }

    private ILLMProvider Counted(ILLMProvider provider) =>
        recorder is null ? provider : new CountingLlmProvider(provider, recorder, time ?? TimeProvider.System, logger);

    private ILLMProvider Build(LlmProviderSetting stored, string? apiKey, HttpClient httpClient)
    {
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
}
