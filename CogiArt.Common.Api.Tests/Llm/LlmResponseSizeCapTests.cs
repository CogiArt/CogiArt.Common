// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Clients.Anthropic;
using CogiArt.Common.Api.Llm.Clients.Gemini;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The model client "llm" never takes more than <c>Llm.MaxResponseBytes</c> of an answer: a buffered answer over the cap (with or
/// without a length) and a stream that grows past it end with the library's fixed text and no word of the answer; a stream is
/// aborted, not drained. An answer just under the cap is read. The clients are built through the real registration with a scripted
/// primary handler and a small cap, for every provider class; the answers carry no Content-Length unless a test says so.
/// </summary>
[TestFixture]
public class LlmResponseSizeCapTests
{
    private const int Cap = 8 * 1024;
    private const int ReadAheadAllowanceBytes = 64 * 1024;
    private const string UpstreamMarker = "upstream-words-7c1f";
    private const string ModelId = "model-x";
    private const string EventStreamMediaType = "text/event-stream";

    private ScriptedLlmHttpClientCustomizer _customizer = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public void SetUp()
    {
        _customizer = new ScriptedLlmHttpClientCustomizer();
        var services = new ServiceCollection().AddLogging().AddSingleton<ILlmHttpClientCustomizer>(_customizer);
        services.Configure<CogiArtCommonOptions>(options => options.Llm.MaxResponseBytes = Cap);
        _services = services.AddCogiArtCommonLlmHttpClients().BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown() => await _services.DisposeAsync();

    [Test]
    public void The_model_client_buffers_at_most_the_configured_cap_and_two_megabytes_by_default()
    {
        Client().MaxResponseContentBufferSize.ShouldBe(Cap);
        using var defaults = new ServiceCollection().AddLogging().AddCogiArtCommonLlmHttpClients().BuildServiceProvider();
        defaults.GetRequiredService<IHttpClientFactory>().CreateClient(LlmHttpClientNames.Llm).MaxResponseContentBufferSize
            .ShouldBe(2 * 1024 * 1024);
    }

    private static IEnumerable<TestCaseData> AllClients()
    {
        yield return new TestCaseData("ollama").SetArgDisplayNames("Generic");
        yield return new TestCaseData("openai").SetArgDisplayNames("OpenAI");
        yield return new TestCaseData("deepseek").SetArgDisplayNames("DeepSeek");
        yield return new TestCaseData("mistral").SetArgDisplayNames("Mistral");
        yield return new TestCaseData("anthropic").SetArgDisplayNames("Anthropic");
        yield return new TestCaseData("google").SetArgDisplayNames("Gemini");
    }

    private static IEnumerable<TestCaseData> AllClientsWithAndWithoutLength() =>
        AllClients().SelectMany(data => new[]
        {
            new TestCaseData(data.Arguments[0], false).SetArgDisplayNames($"{data.Arguments[0]}, no length"),
            new TestCaseData(data.Arguments[0], true).SetArgDisplayNames($"{data.Arguments[0]}, with length"),
        });

    [TestCaseSource(nameof(AllClientsWithAndWithoutLength))]
    public async Task An_oversized_answer_ends_with_the_fixed_text_and_no_upstream_words(string providerId, bool withLength)
    {
        _customizer.Respond = _ => Answer(HttpStatusCode.OK, Padded(Cap * 4), withLength, MediaTypeNames.Application.Json);

        var response = await Provider(providerId).ProcessAsync(Request());

        response.Success.ShouldBeFalse();
        response.Error.ShouldNotBeNull().ShouldContain(LlmProviderErrorTexts.ResponseTooLarge);
        response.Error.ShouldNotContain(UpstreamMarker);
    }

    [TestCase("openai")]
    [TestCase("anthropic")]
    public async Task An_answer_just_under_the_cap_is_read(string providerId)
    {
        var body = providerId == "anthropic"
            ? """{"content":[{"type":"text","text":"ok"}],"stop_reason":"end_turn","usage":{"input_tokens":1,"output_tokens":1}}"""
            : """{"choices":[{"index":0,"message":{"role":"assistant","content":"ok"},"finish_reason":"stop"}]}""";
        var padded = body + new string(' ', Cap - Encoding.UTF8.GetByteCount(body) - 1);
        _customizer.Respond = _ => Answer(HttpStatusCode.OK, padded, false, MediaTypeNames.Application.Json);

        var response = await Provider(providerId).ProcessAsync(Request());

        response.Success.ShouldBeTrue(response.Error);
        response.Content.ShouldBe("ok");
    }

    [TestCaseSource(nameof(AllClients))]
    public async Task A_stream_that_grows_past_the_cap_is_aborted_with_the_fixed_text(string providerId)
    {
        var body = new CountingEventStream(providerId == "anthropic"
            ? "data: {\"type\":\"content_block_delta\",\"index\":0,\"delta\":{\"type\":\"text_delta\",\"text\":\"" + UpstreamMarker + "\"}}\n\n"
            : "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"" + UpstreamMarker + "\"}}]}\n\n", Cap * 64);
        _customizer.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = EventStream(body) };
        var received = new StringBuilder();

        var failure = await Should.ThrowAsync<Exception>(async () =>
        {
            await foreach (var token in Provider(providerId).ProcessStreamAsync(Request()))
            {
                received.Append(token);
            }
        });

        failure.Message.ShouldBe(LlmProviderErrorTexts.ResponseTooLarge);
        failure.ToString().ShouldNotContain(UpstreamMarker + "\"");
        received.Length.ShouldBeLessThan(Cap);
        body.BytesRead.ShouldBeLessThan(Cap + ReadAheadAllowanceBytes);
    }

    [TestCaseSource(nameof(AllClients))]
    public async Task An_oversized_error_body_of_a_stream_ends_with_the_fixed_text(string providerId)
    {
        _customizer.Respond = _ => Answer(HttpStatusCode.InternalServerError, Padded(Cap * 4), false, MediaTypeNames.Application.Json);

        var failure = await Should.ThrowAsync<Exception>(async () =>
        {
            await foreach (var _ in Provider(providerId).ProcessStreamAsync(Request()))
            {
            }
        });

        failure.Message.ShouldBe(LlmProviderErrorTexts.ResponseTooLarge);
    }

    [Test]
    public async Task A_stream_just_under_the_cap_is_read_to_its_end()
    {
        var line = "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"a\"}}]}\n\n";
        var count = (Cap - 1) / Encoding.UTF8.GetByteCount(line);
        var body = new CountingEventStream(line, count * Encoding.UTF8.GetByteCount(line));
        _customizer.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = EventStream(body) };
        var received = new StringBuilder();

        await foreach (var token in Provider("openai").ProcessStreamAsync(Request()))
        {
            received.Append(token);
        }

        received.ToString().ShouldBe(new string('a', count));
    }

    private HttpClient Client() => _services.GetRequiredService<IHttpClientFactory>().CreateClient(LlmHttpClientNames.Llm);

    private ILLMProvider Provider(string providerId)
    {
        var clientType = providerId switch
        {
            "anthropic" => typeof(AnthropicLlmProviderClient),
            "google" => typeof(GeminiLlmProviderClient),
            "openai" => typeof(OpenAiLlmProviderClient),
            "deepseek" => typeof(DeepSeekLlmProviderClient),
            "mistral" => typeof(MistralLlmProviderClient),
            _ => typeof(GenericOpenAiCompatibleLlmProviderClient),
        };
        var logger = typeof(NullLogger<>).MakeGenericType(clientType).GetField(nameof(NullLogger<object>.Instance))!.GetValue(null);
        var provider = (ILLMProvider)Activator.CreateInstance(clientType, Client(), logger, Options.Create(new CogiArtCommonOptions()))!;
        provider.Configure(new LLMProvider
        {
            ProviderId = providerId, ProviderName = providerId,
            BaseUrl = providerId == "google" ? "https://llm.test/v1beta/" : "https://llm.test/v1/", ApiKey = "configured-key",
            ApiVersion = "2023-06-01", RequiresApiKey = true, IsEnabled = true,
        });
        return provider;
    }

    private static LLMProviderRequest Request() => new() { ModelId = ModelId, Message = "hello", MaxTokens = 5 };

    private static string Padded(int bytes) =>
        "{\"error\":{\"message\":\"" + UpstreamMarker + new string('x', bytes) + "\"}}";

    private static HttpResponseMessage Answer(HttpStatusCode status, string body, bool withLength, string mediaType)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        HttpContent content = withLength ? new ByteArrayContent(bytes) : new StreamContent(new NonSeekableStream(bytes));
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        return new HttpResponseMessage(status) { Content = content };
    }

    private static StreamContent EventStream(Stream body)
    {
        var content = new StreamContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue(EventStreamMediaType);
        return content;
    }

    /// <summary>A non-seekable event stream that repeats one event until it has delivered <paramref name="totalBytes"/>.</summary>
    private sealed class CountingEventStream(string line, long totalBytes) : Stream
    {
        private const int ReadChunkBytes = 512;

        private readonly byte[] _line = Encoding.UTF8.GetBytes(line);

        internal long BytesRead { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var take = (int)Math.Min(Math.Min(buffer.Length, ReadChunkBytes), totalBytes - BytesRead);
            for (var index = 0; index < take; index++)
            {
                buffer[index] = _line[(int)((BytesRead + index) % _line.Length)];
            }

            BytesRead += take;
            return take;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Read(buffer.Span));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromResult(Read(buffer.AsSpan(offset, count)));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
