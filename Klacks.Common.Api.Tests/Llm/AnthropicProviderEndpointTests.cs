// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Common.Api.Llm.Settings;
using Klacks.Common.Api.Llm.Clients.Anthropic;
using Klacks.Common.Api.Llm.Providers;
using Klacks.Common.Api.Tests.Testing;
using Klacks.Common.Api.Core;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Klacks.Common.Api.Tests.Llm;

/// <summary>
/// The Anthropic client's key check goes only to the stored endpoint, never to Anthropic's fixed address.
/// </summary>
[TestFixture]
public class AnthropicProviderEndpointTests
{
    private const string ApiKey = "anthropic-endpoint-key-93be";

    [Test]
    public async Task The_key_check_goes_only_to_the_stored_endpoint()
    {
        var handler = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var provider = new AnthropicLlmProviderClient(
            new HttpClient(handler, disposeHandler: false), NullLogger<AnthropicLlmProviderClient>.Instance, Options.Create(new KlacksCommonOptions()));
        provider.Configure(new LLMProvider
        {
            ProviderId = LlmProviderIds.Anthropic, ProviderName = "Anthropic", BaseUrl = "https://anthropic-proxy.test/api/v1/",
            ApiVersion = "2023-06-01", ApiKey = ApiKey, RequiresApiKey = true, IsEnabled = true,
        });

        (await provider.ValidateApiKeyAsync(ApiKey)).ShouldBeTrue();

        handler.Requests.Single().RequestUri.ShouldBe(new Uri("https://anthropic-proxy.test/api/v1/messages"));
    }
}