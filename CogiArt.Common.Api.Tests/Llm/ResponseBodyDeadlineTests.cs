// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Clients.Anthropic;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// A provider that sends its headers and then stalls the body ends within the time limit of the client (its <c>Timeout</c>), also when
/// the call reads the answer as a stream (headers first), where the client's timeout alone covers only the wait for the headers: the
/// streaming call of the OpenAI-compatible family and of Anthropic (a success and an error answer), and the plain call as the reference.
/// For a stream the limit is an idle limit: a stream that keeps sending runs longer than it and completes, one that stalls after some
/// lines ends within it as a provider failure, not as a cancel.
/// </summary>
[TestFixture]
public class ResponseBodyDeadlineTests
{
    private const string StalledStream =
        "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nTransfer-Encoding: chunked\r\n\r\n";
    private const string StalledErrorBody =
        "HTTP/1.1 500 Internal Server Error\r\nContent-Type: application/json\r\nContent-Length: 100\r\n\r\n{\"error\":";
    private const string StalledJsonBody =
        "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 100\r\n\r\n{\"choices\":";
    private const string ChunkedHead =
        "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nTransfer-Encoding: chunked\r\n\r\n";
    private const string OpenAiLine = "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"a\"}}]}\n\n";
    private const string OpenAiDone = "data: [DONE]\n\n";
    private const string AnthropicLine =
        "event: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"index\":0,\"delta\":{\"type\":\"text_delta\",\"text\":\"a\"}}\n\n";
    private const string AnthropicStop = "event: message_stop\ndata: {\"type\":\"message_stop\"}\n\n";
    private const int SteadyLines = 8;
    private const string ModelId = "deadline-model";
    private const string ApiKey = "deadline-test-key";
    private static readonly TimeSpan ClientTimeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SteadyInterval = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan StallInterval = TimeSpan.FromMilliseconds(50);

    [TestCase(StalledStream)]
    [TestCase(StalledErrorBody)]
    public async Task A_stalled_stream_of_an_openai_compatible_provider_ends_within_the_client_timeout(string answer)
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeAsync(answer, holdOpen: true);
        var provider = new GenericOpenAiCompatibleLlmProviderClient(
            new HttpClient { Timeout = ClientTimeout }, NullLogger<GenericOpenAiCompatibleLlmProviderClient>.Instance,
            Options.Create(new CogiArtCommonOptions()));
        provider.Configure(new LLMProvider
        {
            ProviderId = "local", ProviderName = "Local", BaseUrl = server.BaseUrl + "v1/", IsEnabled = true, RequiresApiKey = false,
        });

        await Should.ThrowAsync<OperationCanceledException>(() => DrainAsync(provider).WaitAsync(TestTimeout));
        await served.WaitAsync(TestTimeout);
    }

    [TestCase(StalledStream)]
    [TestCase(StalledErrorBody)]
    public async Task A_stalled_stream_of_anthropic_ends_within_the_client_timeout(string answer)
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeAsync(answer, holdOpen: true);
        var provider = new AnthropicLlmProviderClient(
            new HttpClient { Timeout = ClientTimeout }, NullLogger<AnthropicLlmProviderClient>.Instance, Options.Create(new CogiArtCommonOptions()));
        provider.Configure(new LLMProvider
        {
            ProviderId = LlmProviderIds.Anthropic, ProviderName = "Anthropic", BaseUrl = server.BaseUrl + "v1/",
            ApiVersion = "2023-06-01", ApiKey = ApiKey, RequiresApiKey = true, IsEnabled = true,
        });

        await Should.ThrowAsync<OperationCanceledException>(() => DrainAsync(provider).WaitAsync(TestTimeout));
        await served.WaitAsync(TestTimeout);
    }

    [Test]
    public async Task A_healthy_openai_compatible_stream_longer_than_the_idle_limit_completes()
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeChunkedAsync(ChunkedHead, [.. Enumerable.Repeat(OpenAiLine, SteadyLines), OpenAiDone], SteadyInterval);
        var provider = OpenAiCompatible(server, ClientTimeout);

        var tokens = await CollectAsync(provider).WaitAsync(TestTimeout);

        tokens.Count.ShouldBe(SteadyLines);
        await served.WaitAsync(TestTimeout);
    }

    [Test]
    public async Task A_healthy_anthropic_stream_longer_than_the_idle_limit_completes()
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeChunkedAsync(ChunkedHead, [.. Enumerable.Repeat(AnthropicLine, SteadyLines), AnthropicStop], SteadyInterval);
        var provider = Anthropic(server, ClientTimeout);

        var tokens = await CollectAsync(provider).WaitAsync(TestTimeout);

        tokens.Count.ShouldBe(SteadyLines);
        await served.WaitAsync(TestTimeout);
    }

    [Test]
    public async Task A_stream_that_stalls_after_some_lines_ends_as_a_provider_error_not_as_a_cancel()
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeChunkedAsync(ChunkedHead, [OpenAiLine, OpenAiLine], StallInterval, holdOpen: true);
        var provider = OpenAiCompatible(server, ClientTimeout);
        var reader = new ProviderStreamReader(NullLogger.Instance);
        var started = System.Diagnostics.Stopwatch.StartNew();

        var tokens = await ReadAllAsync(reader, provider).WaitAsync(TestTimeout);

        tokens.Count.ShouldBe(2);
        reader.Failed.ShouldBeTrue();
        reader.Cancelled.ShouldBeFalse();
        reader.Cause.ShouldBeAssignableTo<OperationCanceledException>();
        started.Elapsed.ShouldBeLessThan(TestTimeout);
        await served.WaitAsync(TestTimeout);
    }

    [Test]
    public async Task A_caller_that_cancels_a_stream_still_gets_the_cancellation()
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeAsync(StalledStream, holdOpen: true);
        var provider = new GenericOpenAiCompatibleLlmProviderClient(
            new HttpClient { Timeout = Timeout.InfiniteTimeSpan }, NullLogger<GenericOpenAiCompatibleLlmProviderClient>.Instance,
            Options.Create(new CogiArtCommonOptions()));
        provider.Configure(new LLMProvider
        {
            ProviderId = "local", ProviderName = "Local", BaseUrl = server.BaseUrl + "v1/", IsEnabled = true, RequiresApiKey = false,
        });
        using var caller = new CancellationTokenSource(ClientTimeout);

        await Should.ThrowAsync<OperationCanceledException>(() => DrainAsync(provider, caller.Token).WaitAsync(TestTimeout));
        caller.IsCancellationRequested.ShouldBeTrue();
        await served.WaitAsync(TestTimeout);
    }

    [Test]
    public async Task A_stalled_body_of_a_plain_call_ends_within_the_client_timeout()
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeAsync(StalledJsonBody, holdOpen: true);
        var provider = new GenericOpenAiCompatibleLlmProviderClient(
            new HttpClient { Timeout = ClientTimeout }, NullLogger<GenericOpenAiCompatibleLlmProviderClient>.Instance,
            Options.Create(new CogiArtCommonOptions()));
        provider.Configure(new LLMProvider
        {
            ProviderId = "local", ProviderName = "Local", BaseUrl = server.BaseUrl + "v1/", IsEnabled = true, RequiresApiKey = false,
        });

        var response = await provider.ProcessAsync(new LLMProviderRequest { Message = "hi", ModelId = ModelId }).WaitAsync(TestTimeout);

        response.Success.ShouldBeFalse();
        await served.WaitAsync(TestTimeout);
    }

    private static GenericOpenAiCompatibleLlmProviderClient OpenAiCompatible(LoopbackHttpServer server, TimeSpan timeout)
    {
        var provider = new GenericOpenAiCompatibleLlmProviderClient(
            new HttpClient { Timeout = timeout }, NullLogger<GenericOpenAiCompatibleLlmProviderClient>.Instance,
            Options.Create(new CogiArtCommonOptions()));
        provider.Configure(new LLMProvider
        {
            ProviderId = "local", ProviderName = "Local", BaseUrl = server.BaseUrl + "v1/", IsEnabled = true, RequiresApiKey = false,
        });
        return provider;
    }

    private static AnthropicLlmProviderClient Anthropic(LoopbackHttpServer server, TimeSpan timeout)
    {
        var provider = new AnthropicLlmProviderClient(
            new HttpClient { Timeout = timeout }, NullLogger<AnthropicLlmProviderClient>.Instance, Options.Create(new CogiArtCommonOptions()));
        provider.Configure(new LLMProvider
        {
            ProviderId = LlmProviderIds.Anthropic, ProviderName = "Anthropic", BaseUrl = server.BaseUrl + "v1/",
            ApiVersion = "2023-06-01", ApiKey = ApiKey, RequiresApiKey = true, IsEnabled = true,
        });
        return provider;
    }

    private static async Task<List<string>> CollectAsync(ILLMProvider provider)
    {
        var tokens = new List<string>();
        await foreach (var token in provider.ProcessStreamAsync(new LLMProviderRequest { Message = "hi", ModelId = ModelId }))
        {
            tokens.Add(token);
        }

        return tokens;
    }

    private static async Task<List<string>> ReadAllAsync(ProviderStreamReader reader, ILLMProvider provider)
    {
        var tokens = new List<string>();
        await foreach (var token in reader.ReadAsync(provider, new LLMProviderRequest { Message = "hi", ModelId = ModelId }, ModelId, CancellationToken.None))
        {
            tokens.Add(token);
        }

        return tokens;
    }

    private static async Task DrainAsync(ILLMProvider provider, CancellationToken cancellationToken = default)
    {
        await foreach (var _ in provider.ProcessStreamAsync(new LLMProviderRequest { Message = "hi", ModelId = ModelId }, cancellationToken))
        {
        }
    }
}
