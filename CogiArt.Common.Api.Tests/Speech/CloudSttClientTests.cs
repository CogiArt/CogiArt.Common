// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;
using System.Net;
using System.Text;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The transcription call to a cloud provider through the client the app hands over: address, key and fields of the request per
/// provider, the kinds of a failure, that a source without a client sends nothing, and that neither the key nor the answer is logged.
/// The provider is a fake HTTP handler; nothing leaves the process.
/// </summary>
[TestFixture]
public class CloudSttClientTests
{
    private const string ApiKey = "cloud-stt-key-7d2e";
    private const string BaseUrl = "https://llm.test/v1/";
    private const string AnswerMarker = "provider-words-marker-3b";

    private LogCapture _log = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public void SetUp()
    {
        _log = new LogCapture();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(_log)));
        _services = services.BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown() => await _services.DisposeAsync();

    [TestCase(SpeechModelIds.CloudOpenAi, "gpt-transcribe", "languages[]")]
    [TestCase(SpeechModelIds.CloudMistral, "voxtral-mini-transcribe-3", "language")]
    [TestCase(SpeechModelIds.CloudGroq, "whisper-large-v3", "language")]
    public async Task The_recording_goes_to_the_address_and_key_of_the_app_client_with_the_model_and_the_language(
        string choice, string apiModelId, string languageField)
    {
        var handler = new RecordingHandler(() => Json(HttpStatusCode.OK, "{\"text\":\"Hallo\",\"usage\":{}}"));

        var result = await TranscribeAsync(handler, choice);

        result.Text.ShouldBe("Hallo");
        handler.Uri.ShouldBe(new Uri(BaseUrl + "audio/transcriptions"));
        handler.Authorization.ShouldBe($"Bearer {ApiKey}");
        handler.Fields.Keys.ShouldBe(["file", "model", languageField], ignoreOrder: true);
        handler.Fields["model"].ShouldBe(apiModelId);
        handler.Fields[languageField].ShouldBe("de");
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Redirect)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.OK)]
    [TestCase(HttpStatusCode.TooManyRequests)]
    public async Task An_error_status_or_an_answer_without_a_text_is_a_failure_and_its_words_are_not_logged(HttpStatusCode status)
    {
        var result = await TranscribeAsync(new RecordingHandler(() => Json(status, $"{{\"error\":\"{AnswerMarker}\"}}")), SpeechModelIds.CloudGroq);

        result.Failure.ShouldBe(SpeechFailureKind.CloudFailed);
        var logged = string.Join(Environment.NewLine, _log.AllText);
        logged.ShouldNotContain(AnswerMarker);
        logged.ShouldNotContain(ApiKey);
    }

    [Test]
    public async Task No_connection_is_a_failure_and_a_cancelled_call_is_a_cancellation()
    {
        var broken = new RecordingHandler(() => throw new HttpRequestException(AnswerMarker));

        (await TranscribeAsync(broken, SpeechModelIds.CloudGroq)).Failure.ShouldBe(SpeechFailureKind.CloudFailed);
        string.Join(Environment.NewLine, _log.AllText).ShouldNotContain(AnswerMarker);

        await Should.ThrowAsync<OperationCanceledException>(
            () => TranscribeAsync(broken, SpeechModelIds.CloudGroq, cancellationToken: new CancellationToken(canceled: true)));
    }

    [Test]
    public async Task An_answer_whose_body_never_ends_is_given_up_at_the_time_limit()
    {
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var body = new StalledStream();
        var handler = new RecordingHandler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(body) });

        var call = TranscribeAsync(handler, SpeechModelIds.CloudGroq, time: time);
        await body.Started.WaitAsync(TimeSpan.FromSeconds(30));
        time.Advance(TimeSpan.FromSeconds(SpeechRules.TranscribeTimeoutSeconds));

        (await call.WaitAsync(TimeSpan.FromSeconds(30))).Failure.ShouldBe(SpeechFailureKind.CloudFailed);
    }

    [Test]
    public async Task An_answer_over_the_speech_answer_cap_is_a_failure_and_its_words_are_not_logged()
    {
        var oversized = "{\"text\":\"" + AnswerMarker + new string('x', SpeechRules.MaxServiceAnswerBytes) + "\"}";

        var result = await TranscribeAsync(new RecordingHandler(() => Json(HttpStatusCode.OK, oversized)), SpeechModelIds.CloudGroq);

        result.Failure.ShouldBe(SpeechFailureKind.CloudFailed);
        result.Text.ShouldBeNull();
        string.Join(Environment.NewLine, _log.AllText).ShouldNotContain(AnswerMarker);
    }

    [Test]
    public async Task A_provider_source_without_a_client_sends_nothing_and_says_the_key_is_missing()
    {
        var handler = new RecordingHandler(() => Json(HttpStatusCode.OK, "{\"text\":\"x\"}"));

        var result = await TranscribeAsync(handler, SpeechModelIds.CloudGroq, withClient: false);

        result.Failure.ShouldBe(SpeechFailureKind.CloudKeyMissing);
        handler.Uri.ShouldBeNull();
    }

    private Task<SpeechTranscriptionResult> TranscribeAsync(
        RecordingHandler handler, string choice, bool withClient = true, TimeProvider? time = null,
        CancellationToken cancellationToken = default)
    {
        var model = CloudSpeechModels.Find(choice)!;
        var source = new KeyedProviderSource(withClient ? handler : null);
        return new CloudSttClient(source, _services.GetRequiredService<ILogger<CloudSttClient>>(), time ?? TimeProvider.System)
            .TranscribeAsync(model.ProviderId, model, TestWav.Pcm16Mono(), "de", cancellationToken);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };

    private sealed class RecordingHandler(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        internal Uri? Uri { get; private set; }

        internal string? Authorization { get; private set; }

        internal Dictionary<string, string> Fields { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Uri = request.RequestUri;
            Authorization = request.Headers.Authorization?.ToString();
            foreach (var part in (MultipartFormDataContent)request.Content!)
            {
                Fields[part.Headers.ContentDisposition!.Name!.Trim('"')] = await part.ReadAsStringAsync(cancellationToken);
            }

            return answer();
        }
    }

    private sealed class KeyedProviderSource(HttpMessageHandler? handler) : ICloudSpeechProviderSource
    {
        public Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<string>>(new HashSet<string>(StringComparer.Ordinal));

        public Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken cancellationToken)
        {
            if (handler is null)
            {
                return Task.FromResult<HttpClient?>(null);
            }

            var client = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri(BaseUrl) };
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", ApiKey);
            return Task.FromResult<HttpClient?>(client);
        }
    }

    private sealed class StalledStream : MemoryStream
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Task Started => _started.Task;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }
    }
}
