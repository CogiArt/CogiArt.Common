// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Llm.Clients;
using Klacks.Common.Api.Llm.Clients.Anthropic;
using Klacks.Common.Api.Llm.Providers;
using Klacks.Common.Api.Llm.Settings;
using Klacks.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Common.Api.Tests.Llm;

/// <summary>
/// A provider that sends its headers and then stalls the body ends within the time limit of the client (its <c>Timeout</c>), also when
/// the call reads the answer as a stream (headers first), where the client's timeout alone covers only the wait for the headers: the
/// streaming call of the OpenAI-compatible family and of Anthropic (a success and an error answer), and the plain call as the reference.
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
    private const string ModelId = "deadline-model";
    private const string ApiKey = "deadline-test-key";
    private static readonly TimeSpan ClientTimeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    [TestCase(StalledStream)]
    [TestCase(StalledErrorBody)]
    public async Task A_stalled_stream_of_an_openai_compatible_provider_ends_within_the_client_timeout(string answer)
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeAsync(answer, holdOpen: true);
        var provider = new GenericOpenAiCompatibleLlmProviderClient(
            new HttpClient { Timeout = ClientTimeout }, NullLogger<GenericOpenAiCompatibleLlmProviderClient>.Instance,
            Options.Create(new KlacksCommonOptions()));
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
            new HttpClient { Timeout = ClientTimeout }, NullLogger<AnthropicLlmProviderClient>.Instance, Options.Create(new KlacksCommonOptions()));
        provider.Configure(new LLMProvider
        {
            ProviderId = LlmProviderIds.Anthropic, ProviderName = "Anthropic", BaseUrl = server.BaseUrl + "v1/",
            ApiVersion = "2023-06-01", ApiKey = ApiKey, RequiresApiKey = true, IsEnabled = true,
        });

        await Should.ThrowAsync<OperationCanceledException>(() => DrainAsync(provider).WaitAsync(TestTimeout));
        await served.WaitAsync(TestTimeout);
    }

    [Test]
    public async Task A_caller_that_cancels_a_stream_still_gets_the_cancellation()
    {
        using var server = new LoopbackHttpServer();
        var served = server.ServeAsync(StalledStream, holdOpen: true);
        var provider = new GenericOpenAiCompatibleLlmProviderClient(
            new HttpClient { Timeout = Timeout.InfiniteTimeSpan }, NullLogger<GenericOpenAiCompatibleLlmProviderClient>.Instance,
            Options.Create(new KlacksCommonOptions()));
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
            Options.Create(new KlacksCommonOptions()));
        provider.Configure(new LLMProvider
        {
            ProviderId = "local", ProviderName = "Local", BaseUrl = server.BaseUrl + "v1/", IsEnabled = true, RequiresApiKey = false,
        });

        var response = await provider.ProcessAsync(new LLMProviderRequest { Message = "hi", ModelId = ModelId }).WaitAsync(TestTimeout);

        response.Success.ShouldBeFalse();
        await served.WaitAsync(TestTimeout);
    }

    private static async Task DrainAsync(ILLMProvider provider, CancellationToken cancellationToken = default)
    {
        await foreach (var _ in provider.ProcessStreamAsync(new LLMProviderRequest { Message = "hi", ModelId = ModelId }, cancellationToken))
        {
        }
    }
}
