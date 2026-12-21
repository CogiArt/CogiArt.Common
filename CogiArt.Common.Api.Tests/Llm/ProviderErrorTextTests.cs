// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Clients.Anthropic;
using CogiArt.Common.Api.Llm.Clients.Gemini;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// A provider's error body can echo the key, the prompt or account data: its words never reach the returned error, the exception
/// message or the test result of any client; a known marker in it picks a fixed English text, otherwise the status does.
/// (Deviation from Auditus, which passes the provider's own text on.)
/// </summary>
[TestFixture]
public class ProviderErrorTextTests
{
    private const string Secret = "sk-live-9f3c2a7d41e8";
    private const string Account = "alice@example.test";
    private const string ContextBody =
        """{"error":{"message":"maximum context exceeded for key sk-live-9f3c2a7d41e8 of alice@example.test: <prompt text>"}}""";
    private const string PlainBody = """{"error":{"message":"Bad key sk-live-9f3c2a7d41e8 of alice@example.test: <prompt text>"}}""";

    private static IEnumerable<TestCaseData> Clients()
    {
        yield return new TestCaseData(typeof(GenericOpenAiCompatibleLlmProviderClient), "ollama").SetArgDisplayNames("Generic");
        yield return new TestCaseData(typeof(OpenAiLlmProviderClient), "openai").SetArgDisplayNames("OpenAI");
        yield return new TestCaseData(typeof(DeepSeekLlmProviderClient), "deepseek").SetArgDisplayNames("DeepSeek");
        yield return new TestCaseData(typeof(MistralLlmProviderClient), "mistral").SetArgDisplayNames("Mistral");
        yield return new TestCaseData(typeof(AnthropicLlmProviderClient), "anthropic").SetArgDisplayNames("Anthropic");
        yield return new TestCaseData(typeof(GeminiLlmProviderClient), "google").SetArgDisplayNames("Gemini");
    }

    [TestCaseSource(nameof(Clients))]
    public async Task A_marker_in_the_error_body_gives_a_fixed_text_without_the_upstream_words(Type clientType, string providerId)
    {
        var client = Create(clientType, providerId, ContextBody, HttpStatusCode.BadRequest);

        var response = await client.ProcessAsync(Request());

        response.Success.ShouldBeFalse();
        ShouldCarryNoUpstreamText(response.Error);
    }

    [TestCaseSource(nameof(Clients))]
    public async Task An_error_body_without_a_marker_gives_the_text_of_its_status(Type clientType, string providerId)
    {
        var client = Create(clientType, providerId, PlainBody, HttpStatusCode.BadRequest);

        var response = await client.ProcessAsync(Request());
        var test = await client.TestModelAsync("model-x");
        var stream = await Should.ThrowAsync<Exception>(async () =>
        {
            await foreach (var _ in client.ProcessStreamAsync(Request()))
            {
            }
        });

        response.Success.ShouldBeFalse();
        ShouldCarryNoUpstreamText(response.Error);
        test.Passed.ShouldBeFalse();
        ShouldCarryNoUpstreamText(test.ErrorMessage);
        ShouldCarryNoUpstreamText(stream.ToString());
    }

    [TestCaseSource(nameof(Clients))]
    public async Task A_broken_success_body_or_a_gateway_page_leaves_no_upstream_text(Type clientType, string providerId)
    {
        var broken = Create(clientType, providerId, """{"sk-live-9f3c2a7d41e8": [ "alice@example.test <prompt text>" """, HttpStatusCode.OK);
        var wrongShape = Create(clientType, providerId, """{"choices":"sk-live-9f3c2a7d41e8 alice@example.test <prompt text>","content":7}""", HttpStatusCode.OK);
        var gateway = Create(
            clientType, providerId, "<html><body>Bad gateway sk-live-9f3c2a7d41e8 alice@example.test <prompt text></body></html>", HttpStatusCode.BadGateway);

        foreach (var client in new[] { broken, wrongShape, gateway })
        {
            var response = await client.ProcessAsync(Request());
            var test = await client.TestModelAsync("model-x");

            if (!response.Success)
            {
                ShouldCarryNoUpstreamText(response.Error);
            }

            if (!test.Passed)
            {
                ShouldCarryNoUpstreamText(test.ErrorMessage);
            }
        }

        var gatewayResponse = await gateway.ProcessAsync(Request());
        gatewayResponse.Success.ShouldBeFalse();
    }

    [Test]
    public async Task The_openai_family_maps_the_context_marker_to_its_fixed_text()
    {
        var client = Create(typeof(OpenAiLlmProviderClient), "openai", ContextBody, HttpStatusCode.BadRequest);

        var response = await client.ProcessAsync(Request());

        response.Error!.ShouldContain("Message too long.");
    }

    [Test]
    public async Task Deepseek_still_retries_with_auto_when_the_model_refuses_tool_choice_required()
    {
        var calls = 0;
        var handler = new FuncHttpMessageHandler((_, _) =>
        {
            calls++;
            return Task.FromResult(calls == 1
                ? Answer("""{"error":{"message":"deepseek-reasoner does not support this tool_choice (key sk-live-9f3c2a7d41e8)"}}""", HttpStatusCode.BadRequest)
                : Answer("""{"choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}]}""", HttpStatusCode.OK));
        });
        var client = Configure(new DeepSeekLlmProviderClient(
            new HttpClient(handler), NullLogger<DeepSeekLlmProviderClient>.Instance, Options.Create(new CogiArtCommonOptions())), "deepseek");

        var response = await client.ProcessAsync(new LLMProviderRequest
        {
            ModelId = "deepseek-reasoner-error-text-test", Message = "hi", MaxTokens = 5, ToolChoice = MutationGuardConstants.ToolChoiceRequired,
            AvailableFunctions = [new LLMFunction { Name = "lookup", Description = "Looks up." }],
        });

        response.Success.ShouldBeTrue();
        calls.ShouldBe(2);
    }

    [Test]
    public void A_broken_supported_parameters_value_reports_no_parser_text()
    {
        ModelParameterSupport.TryValidate("{\"temperature\": sk-live-9f3c2a7d41e8}", out var error).ShouldBeFalse();

        error.ShouldNotBeNull().ShouldNotContain(Secret);
    }

    private static void ShouldCarryNoUpstreamText(string? text)
    {
        text.ShouldNotBeNullOrWhiteSpace();
        text.ShouldNotContain(Secret);
        text.ShouldNotContain(Account);
        text.ShouldNotContain("<prompt text>");
    }

    private static ILLMProvider Create(Type clientType, string providerId, string body, HttpStatusCode status)
    {
        var handler = new FuncHttpMessageHandler((_, _) => Task.FromResult(Answer(body, status)));
        var loggerType = typeof(NullLogger<>).MakeGenericType(clientType);
        var logger = loggerType.GetField(nameof(NullLogger<object>.Instance))!.GetValue(null);
        var client = (ILLMProvider)Activator.CreateInstance(clientType, new HttpClient(handler), logger, Options.Create(new CogiArtCommonOptions()))!;
        return Configure(client, providerId);
    }

    private static ILLMProvider Configure(ILLMProvider client, string providerId)
    {
        var baseUrl = providerId switch
        {
            "anthropic" => "https://llm.test/v1/",
            "google" => "https://llm.test/v1beta/",
            _ => "https://llm.test/v1/",
        };
        client.Configure(new LLMProvider
        {
            ProviderId = providerId, ProviderName = providerId, BaseUrl = baseUrl, ApiKey = "configured-key", ApiVersion = "2023-06-01",
            RequiresApiKey = true, IsEnabled = true,
        });
        return client;
    }

    private static LLMProviderRequest Request() => new() { ModelId = "model-x", Message = "hello", MaxTokens = 5 };

    private static HttpResponseMessage Answer(string body, HttpStatusCode status) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };
}