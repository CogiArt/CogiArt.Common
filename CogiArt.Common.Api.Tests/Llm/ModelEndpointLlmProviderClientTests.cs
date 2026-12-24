// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The model update's calls to a stored provider (ported from the app's endpoint client tests): the model list with the provider's
/// own key headers at its stored endpoint, one page, capped; the test call with the fixed prompt, classified by the observed status,
/// never by the provider's text. A destination is refused only when the app's customizer says so.
/// </summary>
[TestFixture]
public class ModelEndpointLlmProviderClientTests
{
    private const string ApiKey = "sync-endpoint-key-5d2e";
    private const string BaseUrl = "https://llm.test/v1/";
    private const string CompletionJson =
        """{"choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}],"usage":{"prompt_tokens":11,"completion_tokens":1,"total_tokens":12}}""";

    private readonly ISecretProtector _protector = LlmFactoryBuilder.Protector();
    private LogCapture _log = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public void SetUp()
    {
        _log = new LogCapture();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(_log)));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(LlmFactoryBuilder.Options()));
        _services = services.BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown() => await _services.DisposeAsync();

    [Test]
    public async Task An_openai_shaped_list_is_read_with_the_key_only_from_the_providers_endpoint()
    {
        var handler = Answering(HttpStatusCode.OK, """{"data":[{"id":"gpt-4o"},{"id":"meta/llama-3","name":"Llama 3"}]}""");

        var list = await ClientWith(handler).ListModelsAsync(Provider("groq"), CancellationToken.None);

        list.Outcome.ShouldBe(ModelListOutcome.Listed);
        list.Models.ShouldBe([new DiscoveredModel("gpt-4o", null), new DiscoveredModel("meta/llama-3", "Llama 3")]);
        var request = handler.Requests.Single();
        (request.Method, request.RequestUri).ShouldBe((HttpMethod.Get, new Uri(BaseUrl + "models")));
        request.Headers.Authorization!.Parameter.ShouldBe(ApiKey);
    }

    [Test]
    public async Task An_anthropic_and_a_gemini_shaped_list_are_read()
    {
        var anthropic = Answering(HttpStatusCode.OK, """{"data":[{"id":"claude-x","display_name":"Claude X"}]}""");
        var gemini = Answering(HttpStatusCode.OK, """{"models":[{"name":"models/gemini-2.5-flash","displayName":"Gemini 2.5 Flash"}]}""");

        var fromAnthropic = await ClientWith(anthropic).ListModelsAsync(Provider(LlmProviderIds.Anthropic, apiVersion: "2023-06-01"), CancellationToken.None);
        var fromGemini = await ClientWith(gemini).ListModelsAsync(Provider(LlmProviderIds.Google), CancellationToken.None);

        fromAnthropic.Models.ShouldBe([new DiscoveredModel("claude-x", "Claude X")]);
        anthropic.Requests.Single().Headers.GetValues("x-api-key").ShouldBe([ApiKey]);
        fromGemini.Models.ShouldBe([new DiscoveredModel("gemini-2.5-flash", "Gemini 2.5 Flash")]);
        gemini.Requests.Single().Headers.GetValues("x-goog-api-key").ShouldBe([ApiKey]);
    }

    [Test]
    public async Task Anthropic_and_gemini_are_asked_for_the_largest_page_and_other_providers_without_a_query()
    {
        var anthropic = Answering(HttpStatusCode.OK, """{"data":[]}""");
        var gemini = Answering(HttpStatusCode.OK, """{"models":[]}""");
        var other = Answering(HttpStatusCode.OK, """{"data":[]}""");

        await ClientWith(anthropic).ListModelsAsync(Provider(LlmProviderIds.Anthropic, apiVersion: "2023-06-01"), CancellationToken.None);
        await ClientWith(gemini).ListModelsAsync(Provider(LlmProviderIds.Google), CancellationToken.None);
        await ClientWith(other).ListModelsAsync(Provider("groq"), CancellationToken.None);

        anthropic.Requests.Single().RequestUri.ShouldBe(new Uri(BaseUrl + "models?limit=1000"));
        gemini.Requests.Single().RequestUri.ShouldBe(new Uri(BaseUrl + "models?pageSize=1000"));
        other.Requests.Single().RequestUri.ShouldBe(new Uri(BaseUrl + "models"));
    }

    [TestCase("""{"data":[{"id":"a"}],"has_more":true}""", true)]
    [TestCase("""{"data":[{"id":"a"}],"has_more":false}""", false)]
    [TestCase("""{"models":[{"name":"models/a"}],"nextPageToken":"page-2"}""", true)]
    [TestCase("""{"models":[{"name":"models/a"}],"nextPageToken":""}""", false)]
    [TestCase("""{"data":[{"id":"a"}],"next_page_token":"page-2"}""", true)]
    [TestCase("""{"data":[{"id":"a"}]}""", false)]
    public async Task A_list_that_signals_more_pages_is_marked_incomplete(string body, bool incomplete)
    {
        var list = await ClientWith(Answering(HttpStatusCode.OK, body)).ListModelsAsync(Provider("groq"), CancellationToken.None);

        (list.Outcome, list.Models.Count, list.Incomplete).ShouldBe((ModelListOutcome.Listed, 1, incomplete));
    }

    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.Found)]
    public async Task A_list_answer_that_is_not_a_success_is_a_provider_error(HttpStatusCode status)
    {
        var list = await ClientWith(Answering(status, """{"error":{"message":"secret provider text"}}""")).ListModelsAsync(Provider("groq"), CancellationToken.None);

        (list.Outcome, list.Models.Count).ShouldBe((ModelListOutcome.ProviderError, 0));
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    public async Task A_list_answer_that_refuses_the_key_is_a_rejected_key(HttpStatusCode status)
    {
        var list = await ClientWith(Answering(status, """{"error":{"message":"secret provider text"}}""")).ListModelsAsync(Provider("groq"), CancellationToken.None);

        (list.Outcome, list.Models.Count).ShouldBe((ModelListOutcome.KeyRejected, 0));
    }

    [TestCase("not json")]
    [TestCase("""{"object":"list"}""")]
    [TestCase("""{"data":"x"}""")]
    public async Task A_list_that_cannot_be_read_is_a_provider_error(string body)
    {
        var list = await ClientWith(Answering(HttpStatusCode.OK, body)).ListModelsAsync(Provider("groq"), CancellationToken.None);

        list.Outcome.ShouldBe(ModelListOutcome.ProviderError);
    }

    [Test]
    public async Task A_list_bigger_than_the_cap_is_a_provider_error()
    {
        var huge = "{\"data\":[" + string.Join(",", Enumerable.Repeat("{\"id\":\"" + new string('m', 90) + "\"}", 50_000)) + "]}";

        var list = await ClientWith(Answering(HttpStatusCode.OK, huge)).ListModelsAsync(Provider("groq"), CancellationToken.None);

        Encoding.UTF8.GetByteCount(huge).ShouldBeGreaterThan(LlmHttpClientLimits.SyncMaxAnswerBytes);
        list.Outcome.ShouldBe(ModelListOutcome.ProviderError);
    }

    [Test]
    public async Task A_destination_the_customizer_refuses_is_destination_not_approved()
    {
        var blocked = new FuncHttpMessageHandler((_, _) =>
            throw new HttpRequestException("refused", new RefusedDestinationException()));
        var customizer = Substitute.For<ILlmHttpClientCustomizer>();
        customizer.IsRefusedDestination(Arg.Any<Exception>())
            .Returns(call => call.Arg<Exception>() is HttpRequestException { InnerException: RefusedDestinationException });

        var list = await ClientWith(blocked, customizer).ListModelsAsync(Provider("groq"), CancellationToken.None);
        var test = await ClientWith(blocked, customizer).TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        (list.Outcome, list.Models.Count).ShouldBe((ModelListOutcome.DestinationNotApproved, 0));
        (test.Passed, test.ErrorKind).ShouldBe((false, (ModelTestErrorKind?)ModelTestErrorKind.DestinationNotApproved));
    }

    [Test]
    public async Task The_outbound_address_guard_refusal_is_its_own_category_not_the_app_refusal()
    {
        var blocked = new FuncHttpMessageHandler((_, _) =>
            throw new HttpRequestException("refused", new CogiArt.Common.Api.Core.Outbound.KcOutboundAddressRefusedException()));

        var list = await ClientWith(blocked).ListModelsAsync(Provider("groq"), CancellationToken.None);
        var test = await ClientWith(blocked).TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        list.Outcome.ShouldBe(ModelListOutcome.AddressNotAllowed);
        test.ErrorKind.ShouldBe(ModelTestErrorKind.AddressNotAllowed);
    }

    [Test]
    public async Task Without_a_customizer_no_destination_is_refused()
    {
        var blocked = new FuncHttpMessageHandler((_, _) =>
            throw new HttpRequestException("refused", new RefusedDestinationException()));

        var list = await ClientWith(blocked).ListModelsAsync(Provider("groq"), CancellationToken.None);
        var test = await ClientWith(blocked).TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        list.Outcome.ShouldBe(ModelListOutcome.Unreachable);
        test.ErrorKind.ShouldBe(ModelTestErrorKind.Unreachable);
    }

    [Test]
    public async Task A_list_request_that_gets_no_answer_is_unreachable()
    {
        var handler = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("connection refused"));

        var list = await ClientWith(handler).ListModelsAsync(Provider("groq"), CancellationToken.None);

        list.Outcome.ShouldBe(ModelListOutcome.Unreachable);
    }

    [Test]
    public async Task A_stored_key_that_cannot_be_decrypted_is_no_key_and_nothing_is_sent()
    {
        var handler = Answering(HttpStatusCode.OK, "{}");
        var provider = Provider("groq");
        provider.ProtectedApiKey = "not-a-protected-payload";

        var list = await ClientWith(handler).ListModelsAsync(provider, CancellationToken.None);

        list.Outcome.ShouldBe(ModelListOutcome.NoKey);
        handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_test_call_sends_only_the_fixed_prompt_with_five_output_tokens_and_reports_the_tokens()
    {
        string? body = null;
        var handler = new FuncHttpMessageHandler(async (request, token) =>
        {
            body = await request.Content!.ReadAsStringAsync(token);
            return Json(HttpStatusCode.OK, CompletionJson);
        });

        var result = await ClientWith(handler).TestModelAsync(Provider("groq"), "llama-3", CancellationToken.None);

        (result.Passed, result.ErrorKind, result.InputTokens, result.OutputTokens).ShouldBe((true, (ModelTestErrorKind?)null, 11, 1));
        var request = handler.Requests.Single();
        request.RequestUri!.ToString().ShouldStartWith(BaseUrl);
        request.Headers.Authorization!.Parameter.ShouldBe(ApiKey);
        var json = JsonDocument.Parse(body!).RootElement;
        json.GetProperty("model").GetString().ShouldBe("llama-3");
        json.GetProperty("max_tokens").GetInt32().ShouldBe(5);
        var messages = json.GetProperty("messages").EnumerateArray().ToList();
        messages.Count.ShouldBe(1);
        messages[0].GetProperty("content").GetString().ShouldBe("Reply with ok");
    }

    [TestCase(HttpStatusCode.Unauthorized, ModelTestErrorKind.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden, ModelTestErrorKind.Unauthorized)]
    [TestCase(HttpStatusCode.TooManyRequests, ModelTestErrorKind.RateLimited)]
    [TestCase(HttpStatusCode.BadRequest, ModelTestErrorKind.Other)]
    [TestCase(HttpStatusCode.InternalServerError, ModelTestErrorKind.Other)]
    public async Task A_refused_test_call_gets_the_kind_of_its_status_and_no_provider_text(HttpStatusCode status, ModelTestErrorKind kind)
    {
        var handler = Answering(status, """{"error":{"message":"provider secret text sk-123"}}""");

        var result = await ClientWith(handler).TestModelAsync(Provider("groq"), "llama-3", CancellationToken.None);

        (result.Passed, result.ErrorKind).ShouldBe((false, (ModelTestErrorKind?)kind));
        string.Join("\n", _log.Messages.Concat(_log.Exceptions)).ShouldNotContain(ApiKey);
    }

    [Test]
    public async Task A_negative_token_count_of_a_test_call_counts_as_zero()
    {
        var answer = """{"choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}],"usage":{"prompt_tokens":-100,"completion_tokens":1,"total_tokens":-99}}""";

        var result = await ClientWith(Answering(HttpStatusCode.OK, answer)).TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        (result.Passed, result.InputTokens, result.OutputTokens).ShouldBe((true, 0, 1));
    }

    [Test]
    public async Task The_thinking_tokens_of_a_gemini_test_call_count_as_output()
    {
        var answer = """{"candidates":[{"content":{"parts":[{"text":"ok"}]},"finishReason":"STOP"}],"usageMetadata":{"promptTokenCount":4,"candidatesTokenCount":1,"thoughtsTokenCount":7}}""";

        var result = await ClientWith(Answering(HttpStatusCode.OK, answer)).TestModelAsync(Provider(LlmProviderIds.Google), "gemini-x", CancellationToken.None);

        (result.Passed, result.InputTokens, result.OutputTokens).ShouldBe((true, 4, 8));
    }

    [Test]
    public async Task A_sent_test_call_that_times_out_or_cannot_be_read_counts_a_conservative_estimate_and_a_refused_one_counts_nothing()
    {
        var hanging = new FuncHttpMessageHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Json(HttpStatusCode.OK, CompletionJson);
        });
        var client = ClientWith(hanging);
        client.TestTimeout = TimeSpan.FromMilliseconds(300);

        var timedOut = await client.TestModelAsync(Provider("groq"), "m", CancellationToken.None);
        var unreadable = await ClientWith(Answering(HttpStatusCode.OK, "{\"choices\":[]}")).TestModelAsync(Provider("groq"), "m", CancellationToken.None);
        var refused = await ClientWith(Answering(HttpStatusCode.Unauthorized, "{}")).TestModelAsync(Provider("groq"), "m", CancellationToken.None);
        var unreachable = await ClientWith(new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("refused")))
            .TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        var estimate = (LlmModelSyncLimits.TestPrompt.Length, LlmModelSyncLimits.TestMaxOutputTokens);
        (timedOut.InputTokens, timedOut.OutputTokens).ShouldBe(estimate);
        (unreadable.InputTokens, unreadable.OutputTokens).ShouldBe(estimate);
        (refused.InputTokens, refused.OutputTokens).ShouldBe((0, 0));
        (unreachable.InputTokens, unreachable.OutputTokens).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_success_answer_that_cannot_be_read_is_a_bad_answer()
    {
        var result = await ClientWith(Answering(HttpStatusCode.OK, "{\"choices\":[]}")).TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        (result.Passed, result.ErrorKind).ShouldBe((false, (ModelTestErrorKind?)ModelTestErrorKind.BadAnswer));
    }

    [Test]
    public async Task A_test_call_that_gets_no_answer_is_unreachable_and_one_that_hangs_is_a_timeout()
    {
        var refused = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("connection refused"));
        var hanging = new FuncHttpMessageHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Json(HttpStatusCode.OK, CompletionJson);
        });

        var unreachable = await ClientWith(refused).TestModelAsync(Provider("groq"), "m", CancellationToken.None);
        var client = ClientWith(hanging);
        client.TestTimeout = TimeSpan.FromMilliseconds(300);
        var timedOut = await client.TestModelAsync(Provider("groq"), "m", CancellationToken.None);

        unreachable.ErrorKind.ShouldBe(ModelTestErrorKind.Unreachable);
        timedOut.ErrorKind.ShouldBe(ModelTestErrorKind.Timeout);
    }

    [Test]
    public void The_real_sync_client_follows_no_redirect_caps_the_answer_and_is_bounded_in_time()
    {
        using var services = new ServiceCollection().AddLogging().AddCogiArtCommonLlmHttpClients().BuildServiceProvider();

        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(LlmHttpClientNames.Sync);
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(LlmHttpClientNames.Sync);

        Primary(handler).AllowAutoRedirect.ShouldBeFalse();
        client.MaxResponseContentBufferSize.ShouldBe(LlmHttpClientLimits.SyncMaxAnswerBytes);
        client.Timeout.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(LlmHttpClientLimits.SyncTimeoutSeconds));
    }

    private static SocketsHttpHandler Primary(HttpMessageHandler handler)
    {
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        return (SocketsHttpHandler)handler;
    }

    private ModelEndpointLlmProviderClient ClientWith(HttpMessageHandler handler, ILlmHttpClientCustomizer? customizer = null)
    {
        customizer ??= new NoLlmHttpClientCustomizer();
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LlmHttpClientNames.Sync)
            .Returns(_ => new HttpClient(new ResponseObservingHandler(customizer) { InnerHandler = handler }, disposeHandler: false));
        var options = Microsoft.Extensions.Options.Options.Create(LlmFactoryBuilder.Options());
        var providers = new LlmProviderFactory(
            _services, Substitute.For<IHttpClientFactory>(), Substitute.For<ILlmSettingsRepository>(), Substitute.For<ILlmTaskModelRepository>(),
            new LlmTaskRegistry(options), LlmFactoryBuilder.Usability(_protector), NullLogger<LlmProviderFactory>.Instance,
            new NoLlmProviderRest());
        return new ModelEndpointLlmProviderClient(factory, providers, customizer, NullLogger<ModelEndpointLlmProviderClient>.Instance);
    }

    private sealed class RefusedDestinationException : Exception;

    private LlmProviderSetting Provider(string providerId, string? apiVersion = "v1") => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = BaseUrl, ApiVersion = apiVersion,
        ProtectedApiKey = _protector.Protect(ApiKey), RequiresApiKey = true, IsEnabled = true, Priority = 1,
    };

    private static FuncHttpMessageHandler Answering(HttpStatusCode status, string body) =>
        new((_, _) => Task.FromResult(Json(status, body)));

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };
}
