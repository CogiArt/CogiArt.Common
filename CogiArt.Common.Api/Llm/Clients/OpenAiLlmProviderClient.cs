// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Llm.Clients;

public class OpenAiLlmProviderClient : OpenAiCompatibleLlmProviderClient
{
    public override string ProviderId => _providerConfig!.ProviderId;
    public override string ProviderName => _providerConfig!.ProviderName;

    // Verified against the OpenAI Chat Completions API, which documents stream_options.include_usage.
    protected override bool SupportsStreamUsage => true;

    public OpenAiLlmProviderClient(HttpClient httpClient, ILogger<OpenAiLlmProviderClient> logger, IOptions<CogiArtCommonOptions> options)
        : base(httpClient, logger)
    {
    }

    public override Task<List<LLMModelDiscovery>?> GetAvailableModelsAsync() => GetModelsFromOpenAIApiAsync();
}