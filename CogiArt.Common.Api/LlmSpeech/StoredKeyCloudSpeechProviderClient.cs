// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Speech.Cloud;

namespace CogiArt.Common.Api.LlmSpeech;

/// <summary>
/// The default cloud speech providers of an app that keeps its keys in the library's provider table. A cloud recognition model can be
/// used when its own provider (<see cref="CloudSpeechModels"/>) is stored, switched on, holds a key (also when it is stored as needing
/// none) that still opens (<see cref="LlmModelUsability.IsKeyUnreadable"/>; a key of another key ring is not offered, the status then
/// says that the key is missing and the provider card of the LLM area says that it no longer opens) and its endpoint is allowed
/// (<see cref="LlmEndpointPolicy.IsUsable"/>). Its client is the named client
/// <see cref="LlmHttpClientNames.CloudStt"/> (so the app's <see cref="ILlmHttpClientCustomizer"/> applies), configured by the provider
/// factory from the stored key: base address and key header. Null when the provider cannot be used or its key cannot be decrypted; the
/// key never reaches a log line. An app with its own source registers it before <c>AddCogiArtCommon</c>.
/// </summary>
/// <param name="settings">The stored providers</param>
/// <param name="endpointPolicy">The endpoint rule and readiness with the app's switch for a key over plain http</param>
/// <param name="httpClientFactory">Creates the named cloud speech client</param>
/// <param name="providers">Configures the client from the stored provider and its decrypted key</param>
/// <param name="usability">Tells whether the stored key still opens</param>
public sealed class StoredKeyCloudSpeechProviderClient(
    ILlmSettingsRepository settings,
    LlmEndpointPolicy endpointPolicy,
    IHttpClientFactory httpClientFactory,
    LlmProviderFactory providers,
    LlmModelUsability usability,
    ILlmProviderRest rest)
    : ICloudSpeechProviderSource
{
    public async Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken cancellationToken)
    {
        var stored = await settings.ListProvidersAsync(cancellationToken);
        var usable = new HashSet<string>(StringComparer.Ordinal);
        foreach (var provider in stored.Where(Serves))
        {
            if (!await rest.IsRestingAsync(provider, cancellationToken))
            {
                usable.Add(provider.ProviderId);
            }
        }

        return usable;
    }

    public async Task<bool> IsRestingAsync(string providerId, CancellationToken cancellationToken) =>
        await settings.FindProviderAsync(providerId, cancellationToken) is { } provider
        && await rest.IsRestingAsync(provider, cancellationToken);
    

    public async Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken cancellationToken)
    {
        var provider = await settings.FindProviderAsync(providerId, cancellationToken);
        if (provider is null || !Serves(provider))
        {
            return null;
        }

        var client = httpClientFactory.CreateClient(LlmHttpClientNames.CloudStt);
        if (await providers.CreateProviderAsync(provider, client, cancellationToken) is null || client.BaseAddress is null)
        {
            client.Dispose();
            return null;
        }

        return client;
    }

    private bool Serves(LlmProviderSetting provider) =>
        CloudSpeechModels.All.Any(model => string.Equals(model.ProviderId, provider.ProviderId, StringComparison.Ordinal))
        && !string.IsNullOrEmpty(provider.ProtectedApiKey)
        && endpointPolicy.IsUsable(provider)
        && !usability.IsKeyUnreadable(provider);
}
