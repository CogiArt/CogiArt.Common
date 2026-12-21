// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Clients.Anthropic;
using CogiArt.Common.Api.Llm.Clients.Gemini;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// Every provider reports an answer that the output-token limit ended (finish_reason "length", stop_reason "max_tokens", finishReason
/// "MAX_TOKENS") as OutputTruncated, read from recorded response JSON through the real request path; a complete answer is not. The
/// generic provider sends Qwen Cloud's thinking switch only to a Qwen endpoint and only when the caller disables thinking, and repeats
/// a call once without it when the endpoint refuses it.
/// </summary>
[TestFixture]
public class ProviderOutputTruncationTests
{
    private const string TestBaseUrl = "http://llm.test/v1/";
    private const string QwenBaseUrl = "https://token-plan.maas.qwencloudapi.com/compatible-mode/v1/";
    private const string AlibabaBaseUrl = "https://dashscope-intl.aliyuncs.com/compatible-mode/v1/";
    private const string LookAlikeBaseUrl = "https://evilqwencloudapi.com/compatible-mode/v1/";
    private const string ThinkingRefusal = """{"error":{"message":"The value of the enable_thinking parameter is restricted to True."}}""";
    private const string OtherRefusal = """{"error":{"message":"Range of max_tokens should be [1, 32768]."}}""";
    private const string ApiKey = "test-key";
    private const string AnthropicApiVersion = "2023-06-01";
    private const string ModelId = "test-model";
    private const string CutText = "Guten Morgen. 10 deiner Notizen sind dringend, und 14 neue sind dazuge";
    private const string WholeText = "Guten Morgen. 14 neue Notizen sind dazugekommen.";
    private const string EnableThinkingField = "enable_thinking";

    private const string OpenAiFamily = "OpenAi";
    private const string AnthropicFamily = "Anthropic";
    private const string GeminiFamily = "Gemini";

    private static IEnumerable<TestCaseData> Providers()
    {
        yield return new TestCaseData(typeof(GenericOpenAiCompatibleLlmProviderClient), "ollama", OpenAiFamily).SetArgDisplayNames("Generic");
        yield return new TestCaseData(typeof(OpenAiLlmProviderClient), "openai", OpenAiFamily).SetArgDisplayNames("OpenAI");
        yield return new TestCaseData(typeof(DeepSeekLlmProviderClient), "deepseek", OpenAiFamily).SetArgDisplayNames("DeepSeek");
        yield return new TestCaseData(typeof(MistralLlmProviderClient), "mistral", OpenAiFamily).SetArgDisplayNames("Mistral");
        yield return new TestCaseData(typeof(AnthropicLlmProviderClient), "anthropic", AnthropicFamily).SetArgDisplayNames("Anthropic");
        yield return new TestCaseData(typeof(GeminiLlmProviderClient), "google", GeminiFamily).SetArgDisplayNames("Gemini");
    }

    [TestCaseSource(nameof(Providers))]
    public async Task An_answer_ended_by_the_output_limit_is_reported_as_truncated(Type providerType, string providerId, string family)
    {
        var handler = new ScriptedJsonHttpMessageHandler((HttpStatusCode.OK, Body(family, CutText, truncated: true)));

        var response = await ProcessAsync(providerType, providerId, TestBaseUrl, handler, Request());

        response.Success.ShouldBeTrue();
        response.Content.ShouldBe(CutText);
        response.OutputTruncated.ShouldBeTrue();
    }

    [TestCaseSource(nameof(Providers))]
    public async Task A_complete_answer_is_not_reported_as_truncated(Type providerType, string providerId, string family)
    {
        var handler = new ScriptedJsonHttpMessageHandler((HttpStatusCode.OK, Body(family, WholeText, truncated: false)));

        var response = await ProcessAsync(providerType, providerId, TestBaseUrl, handler, Request());

        response.Success.ShouldBeTrue();
        response.Content.ShouldBe(WholeText);
        response.OutputTruncated.ShouldBeFalse();
    }

    [Test]
    public async Task A_qwen_answer_whose_thinking_used_up_the_limit_is_reported_as_truncated()
    {
        const string recorded = """
            {"id":"chatcmpl-q1","object":"chat.completion","model":"qwen4-max",
             "choices":[{"index":0,"message":{"role":"assistant","content":"Guten Morgen. 10 deiner Notizen sind dringend, und 14 neue sind dazuge",
               "reasoning_content":"The owner gets a German greeting with the facts given."},"finish_reason":"length"}],
             "usage":{"prompt_tokens":185,"completion_tokens":200,"total_tokens":385,"completion_tokens_details":{"reasoning_tokens":180}}}
            """;
        var handler = new ScriptedJsonHttpMessageHandler((HttpStatusCode.OK, recorded));

        var response = await ProcessAsync(typeof(GenericOpenAiCompatibleLlmProviderClient), "qwen", QwenBaseUrl, handler, Request());

        response.Content.ShouldBe(CutText);
        response.OutputTruncated.ShouldBeTrue();
    }

    [Test]
    public async Task A_request_without_thinking_to_a_qwen_endpoint_sends_the_thinking_switch_off()
    {
        var handler = new ScriptedJsonHttpMessageHandler((HttpStatusCode.OK, Body(OpenAiFamily, WholeText, truncated: false)));

        await ProcessAsync(typeof(GenericOpenAiCompatibleLlmProviderClient), "qwen", QwenBaseUrl, handler, Request(ThinkingBudgetConstants.Disabled));

        EnableThinking(handler.RequestBodies.Single()).ShouldBe(false);
    }

    [Test]
    public async Task An_alibaba_model_studio_endpoint_also_gets_the_thinking_switch()
    {
        var handler = new ScriptedJsonHttpMessageHandler((HttpStatusCode.OK, Body(OpenAiFamily, WholeText, truncated: false)));

        await ProcessAsync(typeof(GenericOpenAiCompatibleLlmProviderClient), "qwen", AlibabaBaseUrl, handler, Request(ThinkingBudgetConstants.Disabled));

        EnableThinking(handler.RequestBodies.Single()).ShouldBe(false);
    }

    [Test]
    public async Task A_host_that_only_ends_with_the_same_letters_gets_no_thinking_switch()
    {
        var handler = new ScriptedJsonHttpMessageHandler((HttpStatusCode.OK, Body(OpenAiFamily, WholeText, truncated: false)));

        await ProcessAsync(typeof(GenericOpenAiCompatibleLlmProviderClient), "qwen", LookAlikeBaseUrl, handler, Request(ThinkingBudgetConstants.Disabled));

        EnableThinking(handler.RequestBodies.Single()).ShouldBeNull();
    }

    [Test]
    public async Task A_refused_retry_is_final_and_the_call_is_not_made_a_third_time()
    {
        var handler = new ScriptedJsonHttpMessageHandler((HttpStatusCode.BadRequest, ThinkingRefusal), (HttpStatusCode.BadRequest, OtherRefusal));

        var response = await ProcessAsync(
            typeof(GenericOpenAiCompatibleLlmProviderClient), "qwen", QwenBaseUrl, handler, Request(ThinkingBudgetConstants.Disabled));

        response.Success.ShouldBeFalse();
        handler.RequestBodies.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_400_without_the_thinking_switch_is_not_repeated()
    {
        var handler = new ScriptedJsonHttpMessageHandler((HttpStatusCode.BadRequest, OtherRefusal));

        var response = await ProcessAsync(typeof(GenericOpenAiCompatibleLlmProviderClient), "qwen", QwenBaseUrl, handler, Request());

        response.Success.ShouldBeFalse();
        handler.RequestBodies.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_request_that_keeps_thinking_sends_no_thinking_switch_to_a_qwen_endpoint()
    {
        var handler = new ScriptedJsonHttpMessageHandler((HttpStatusCode.OK, Body(OpenAiFamily, WholeText, truncated: false)));

        await ProcessAsync(typeof(GenericOpenAiCompatibleLlmProviderClient), "qwen", QwenBaseUrl, handler, Request());

        EnableThinking(handler.RequestBodies.Single()).ShouldBeNull();
    }

    [Test]
    public async Task Another_endpoint_never_receives_the_thinking_switch()
    {
        var handler = new ScriptedJsonHttpMessageHandler((HttpStatusCode.OK, Body(OpenAiFamily, WholeText, truncated: false)));

        await ProcessAsync(typeof(GenericOpenAiCompatibleLlmProviderClient), "ollama", TestBaseUrl, handler, Request(ThinkingBudgetConstants.Disabled));

        EnableThinking(handler.RequestBodies.Single()).ShouldBeNull();
    }

    [Test]
    public async Task A_refused_thinking_switch_is_dropped_and_the_call_is_repeated_once()
    {
        var handler = new ScriptedJsonHttpMessageHandler(
            (HttpStatusCode.BadRequest, ThinkingRefusal),
            (HttpStatusCode.OK, Body(OpenAiFamily, WholeText, truncated: false)));

        var response = await ProcessAsync(
            typeof(GenericOpenAiCompatibleLlmProviderClient), "qwen", QwenBaseUrl, handler, Request(ThinkingBudgetConstants.Disabled));

        response.Success.ShouldBeTrue();
        response.Content.ShouldBe(WholeText);
        handler.RequestBodies.Count.ShouldBe(2);
        EnableThinking(handler.RequestBodies[0]).ShouldBe(false);
        EnableThinking(handler.RequestBodies[1]).ShouldBeNull();
    }

    private static LLMProviderRequest Request(int? thinkingBudgetTokens = null) => new()
    {
        Message = "hi",
        ModelId = ModelId,
        MaxTokens = 200,
        ThinkingBudgetTokens = thinkingBudgetTokens,
    };

    private static async Task<LLMProviderResponse> ProcessAsync(
        Type providerType, string providerId, string baseUrl, ScriptedJsonHttpMessageHandler handler, LLMProviderRequest request)
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(CapturingLogger<>));
        services.AddSingleton<LogCapture>();
        services.AddSingleton(Options.Create(new CogiArtCommonOptions()));
        var serviceProvider = services.BuildServiceProvider();
        var provider = (ILLMProvider)ActivatorUtilities.CreateInstance(serviceProvider, providerType, new HttpClient(handler));
        provider.Configure(new LLMProvider
        {
            ProviderId = providerId,
            ProviderName = providerId,
            ApiKey = ApiKey,
            BaseUrl = baseUrl,
            ApiVersion = AnthropicApiVersion,
            IsEnabled = true,
            RequiresApiKey = true,
        });
        return await provider.ProcessAsync(request);
    }

    private static bool? EnableThinking(string requestBody)
    {
        using var document = JsonDocument.Parse(requestBody);
        return document.RootElement.TryGetProperty(EnableThinkingField, out var value) ? value.GetBoolean() : null;
    }

    private static string Body(string family, string text, bool truncated) => family switch
    {
        OpenAiFamily => JsonSerializer.Serialize(new
        {
            id = "chatcmpl-1",
            @object = "chat.completion",
            choices = new[]
            {
                new { index = 0, message = new { role = "assistant", content = text }, finish_reason = truncated ? "length" : "stop" },
            },
            usage = new { prompt_tokens = 185, completion_tokens = 200, total_tokens = 385 },
        }),
        AnthropicFamily => JsonSerializer.Serialize(new
        {
            id = "msg_1",
            type = "message",
            role = "assistant",
            content = new[] { new { type = "text", text } },
            stop_reason = truncated ? "max_tokens" : "end_turn",
            usage = new { input_tokens = 185, output_tokens = 200 },
        }),
        GeminiFamily => JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new { content = new { role = "model", parts = new[] { new { text } } }, finishReason = truncated ? "MAX_TOKENS" : "STOP" },
            },
            usageMetadata = new { promptTokenCount = 185, candidatesTokenCount = 200, totalTokenCount = 385 },
        }),
        _ => throw new ArgumentOutOfRangeException(nameof(family)),
    };
}
