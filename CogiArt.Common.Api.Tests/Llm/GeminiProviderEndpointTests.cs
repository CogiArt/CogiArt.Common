// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Clients.Gemini;
using CogiArt.Common.Api.Tests.Testing;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The Google client sends every request only to the stored endpoint: requests with a system prompt or tools go to the stored
/// endpoint with its last "v1/" segment replaced by "v1beta/", never to Google's fixed address; with a stored endpoint that does not end
/// in "v1/" or "v1beta/" every generate and stream request is refused before anything is sent.
/// </summary>
[TestFixture]
public class GeminiProviderEndpointTests
{
    private const string ApiKey = "gemini-endpoint-key-41af";
    private const string ProxyHost = "gemini-proxy.test";
    private const string ProxyBase = "https://gemini-proxy.test/google/v1/";
    private const string GenerateJson =
        """{"candidates":[{"content":{"parts":[{"text":"ok"}]},"finishReason":"STOP"}],"usageMetadata":{"promptTokenCount":3,"candidatesTokenCount":1}}""";

    [Test]
    public async Task Every_request_goes_only_to_the_stored_host_also_with_a_system_prompt_or_tools()
    {
        var handler = Answering();
        var provider = ProviderOn(ProxyBase, handler);

        var plain = await provider.ProcessAsync(Request());
        var withSystemPrompt = await provider.ProcessAsync(Request(systemPrompt: true));
        var withTools = await provider.ProcessAsync(Request(tools: true));
        await DrainAsync(provider.ProcessStreamAsync(Request(systemPrompt: true)));
        await DrainAsync(provider.ProcessStreamAsync(Request(tools: true)));
        await DrainAsync(provider.ProcessStreamAsync(Request()));

        (plain.Success, withSystemPrompt.Success, withTools.Success).ShouldBe((true, true, true));
        handler.Requests.Count.ShouldBe(6);
        handler.Requests.ShouldAllBe(request => request.RequestUri!.Host == ProxyHost);
        handler.Requests.Select(request => request.RequestUri!.AbsolutePath).ShouldBe(
        [
            "/google/v1/models/gemini-x:generateContent",
            "/google/v1beta/models/gemini-x:generateContent",
            "/google/v1beta/models/gemini-x:generateContent",
            "/google/v1beta/models/gemini-x:streamGenerateContent",
            "/google/v1beta/models/gemini-x:streamGenerateContent",
            "/google/v1/models/gemini-x:streamGenerateContent",
        ]);
    }

    [Test]
    public async Task A_stored_v1beta_endpoint_is_used_as_it_is()
    {
        var handler = Answering();

        await ProviderOn("https://gemini-proxy.test/v1beta/", handler).ProcessAsync(Request(systemPrompt: true));

        handler.Requests.Single().RequestUri!.ToString().ShouldBe("https://gemini-proxy.test/v1beta/models/gemini-x:generateContent");
    }

    [Test]
    public async Task With_a_stored_endpoint_that_does_not_end_in_v1_or_v1beta_every_request_is_refused_unsent()
    {
        var handler = Answering();
        var provider = ProviderOn("https://gemini-proxy.test/custom/", handler);

        var plain = await provider.ProcessAsync(Request());
        var withSystemPrompt = await provider.ProcessAsync(Request(systemPrompt: true));
        var withTools = await provider.ProcessAsync(Request(tools: true));
        var streamRefusal = await Should.ThrowAsync<InvalidOperationException>(() => DrainAsync(provider.ProcessStreamAsync(Request(systemPrompt: true))));
        await Should.ThrowAsync<InvalidOperationException>(() => DrainAsync(provider.ProcessStreamAsync(Request())));

        (plain.Success, withSystemPrompt.Success, withTools.Success).ShouldBe((false, false, false));
        handler.Requests.ShouldBeEmpty();
        string.Join("\n", plain.Error, withSystemPrompt.Error, withTools.Error, streamRefusal.Message).ShouldNotContain(ApiKey);
    }

    [Test]
    public async Task Gemini_pro_with_budget_zero_sends_no_thinking_config()
    {
        var bodies = new List<string>();
        var handler = new FuncHttpMessageHandler(async (request, token) =>
        {
            bodies.Add(await request.Content!.ReadAsStringAsync(token));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(GenerateJson, Encoding.UTF8, MediaTypeNames.Application.Json) };
        });
        var provider = ProviderOn(ProxyBase, handler);

        var pro = await provider.ProcessAsync(new LLMProviderRequest
        {
            ModelId = "gemini-2.5-pro", Message = "hello", MaxTokens = 5, ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
        });
        var flash = await provider.ProcessAsync(new LLMProviderRequest
        {
            ModelId = "gemini-2.5-flash", Message = "hello", MaxTokens = 5, ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
        });

        (pro.Success, flash.Success).ShouldBe((true, true));
        bodies[0].ShouldNotContain("thinkingConfig", Case.Insensitive);
        bodies[1].ShouldContain("thinkingConfig", Case.Insensitive);
    }

    private static ILLMProvider ProviderOn(string baseUrl, FuncHttpMessageHandler handler)
    {
        var provider = new GeminiLlmProviderClient(
            new HttpClient(handler, disposeHandler: false), NullLogger<GeminiLlmProviderClient>.Instance, Options.Create(new CogiArtCommonOptions()));
        provider.Configure(new LLMProvider
        {
            ProviderId = LlmProviderIds.Google, ProviderName = "Google", BaseUrl = baseUrl, ApiKey = ApiKey, RequiresApiKey = true, IsEnabled = true,
        });
        return provider;
    }
    private static LLMProviderRequest Request(bool systemPrompt = false, bool tools = false) => new()
    {
        ModelId = "gemini-x",
        Message = "hello",
        SystemPrompt = systemPrompt ? "You are a test." : string.Empty,
        AvailableFunctions = tools ? [new LLMFunction { Name = "lookup", Description = "Looks up." }] : [],
        MaxTokens = 5,
    };

    private static async Task DrainAsync(IAsyncEnumerable<string> stream)
    {
        await foreach (var _ in stream)
        {
        }
    }

    private static FuncHttpMessageHandler Answering() => new((request, _) =>
    {
        var streaming = request.RequestUri!.AbsolutePath.Contains("streamGenerateContent", StringComparison.Ordinal);
        var body = streaming ? $"data: {GenerateJson}\n\n" : GenerateJson;
        var mediaType = streaming ? MediaTypeNames.Text.EventStream : MediaTypeNames.Application.Json;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, mediaType) });
    });
}
