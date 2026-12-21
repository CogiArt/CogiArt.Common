// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Speech.Voice;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// No log line of a transcription contains the transcript, a glossary term, the audio, the key, the address of a service or a service's
/// words: on the local and the cloud path, with the cleanup and the AI correction switched on, for a success, a refused cleanup, a
/// failing correction and a failing recognition, with every category at Trace. The answers carry neither the key, the address, the
/// audio nor the words of a service. The duration line is written each time. The same holds for spoken replies: the real synthesis
/// service and the real voice client run every outcome (success, busy, refused with a message, a missing voice, a success that is no
/// audio, no answer, a throwing service) with markers in the spoken text, in the service's error message and in its answer body, and
/// no marker reaches a log line, an exception text, the failure answer or the string form of the input, the result or the status.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechLogLeakTests
{
    private const string TranscribePath = "/api/speech/transcribe?language=de&correct=true";
    private const string SettingsPath = "/api/speech/settings";
    private const string SynthesizePath = "/api/speech/synthesize";
    private const string VoicePath = "/api/speech/voice";
    private const string ServiceHost = "stt-leak-host-5c.example.org";
    private const string CleanupHost = "cleanup-leak-host-9f.example.org";
    private const string ServiceKey = "stt-leak-key-0b6e";
    private const string TextMarker = "Leaktextmarker";
    private const string Term = "Glossarleakterm";
    private const string Mishearing = "Glossarlekterm";
    private const string AudioMarker = "audio-leak-marker-77";
    private const string ServiceWords = "service-words-leak-2a";
    private const string ModelWords = "model-words-leak-4d";

    private static readonly string[] TraceCategories = ["Microsoft", "System.Net.Http", "Klacks"];
    private static readonly string[] LoggingExempt = ["Microsoft.AspNetCore.Hosting.Diagnostics"];

    private Func<HttpResponseMessage> _recognition = null!;
    private Func<HttpResponseMessage> _cleanup = null!;
    private FakeLocalSttService _service = null!;
    private FakeLocalSttService _cleanupService = null!;
    private FakeCloudSpeechProviderSource _cloud = null!;
    private ISpeechCorrectionModelResolver _resolver = null!;
    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _service = new FakeLocalSttService((_, _) => Task.FromResult(_recognition()));
        _cleanupService = new FakeLocalSttService((_, _) => Task.FromResult(_cleanup()));
        _cloud = new FakeCloudSpeechProviderSource(CloudSpeechModels.GroqProviderId) { Handler = _service };
        _resolver = Substitute.For<ISpeechCorrectionModelResolver>();
        _host = await TestHost.StartSpeechAsync(
            speech =>
            {
                speech.LocalSttUrl = $"https://{ServiceHost}/";
                speech.ApiKey = ServiceKey;
                speech.CleanupUrl = $"http://{CleanupHost}:8090/";
            },
            services =>
            {
                services.AddLogging(logging =>
                {
                    logging.SetMinimumLevel(LogLevel.Trace);
                    foreach (var category in TraceCategories)
                    {
                        logging.AddFilter(category, LogLevel.Trace);
                    }
                });
                services.AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _service);
                services.AddHttpClient(LocalCleanupContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _cleanupService);
                services.AddSingleton<ICloudSpeechProviderSource>(_cloud);
                services.AddSingleton(_resolver);
            });
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await _host.DisposeAsync();
        _service.Dispose();
        _cleanupService.Dispose();
    }

    [TestCase(SpeechModelIds.Recognition)]
    [TestCase(SpeechModelIds.CloudGroq)]
    public async Task No_log_line_holds_the_transcript_a_term_the_audio_the_key_the_address_or_a_service_answer(string model)
    {
        await TestDatabase.ResetAsync();
        _host.Services.GetRequiredService<SpeechModelInstallStatus>().AllReady();
        _host.Logs.Clear();
        await AddGlossaryEntryAsync();
        (await _host.Client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", recognitionModel = model, cleanup = true, aiCorrection = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var heard = $"ähm frag {Mishearing} nach dem {TextMarker} bitte";
        var responses = new List<string>();

        _recognition = () => Json(HttpStatusCode.OK, $"{{\"text\":\"{heard}\"}}");
        _cleanup = () => Json(HttpStatusCode.OK, Completion($"Frag {Term} nach dem {TextMarker}."));
        UseModel(new FakeCorrectionModel((_, _) => throw new HttpRequestException(ModelWords + TextMarker)));
        responses.Add(await TranscribeAsync());

        _cleanup = () => Json(HttpStatusCode.OK, Completion($"{ServiceWords} {TextMarker} 42"));
        UseModel(FakeCorrectionModel.Says($"Frag {Term} nach dem {TextMarker} bitte"));
        responses.Add(await TranscribeAsync());

        _cleanup = () => Json(HttpStatusCode.InternalServerError, ServiceWords + TextMarker);
        UseModel(FakeCorrectionModel.Says(ModelWords + " " + TextMarker + " und ganz viel mehr Text als vorher gesagt"));
        responses.Add(await TranscribeAsync());

        _recognition = () => Json(HttpStatusCode.InternalServerError, $"{{\"error\":\"{ServiceWords}{TextMarker}\"}}");
        responses.Add(await TranscribeAsync());

        var entries = _host.Logs.Entries.Where(entry => !LoggingExempt.Contains(entry.Category)).ToList();
        entries.Count(entry => entry.Template == SpeechDurationLog.Message).ShouldBe(4);
        SecretLeakScan.FindLeak(
            [("key", ServiceKey), ("address", ServiceHost), ("cleanup address", CleanupHost), ("audio", AudioMarker), ("service words", ServiceWords),
                ("model words", ModelWords)],
            [("transcript", TextMarker), ("term", Term), ("mishearing", Mishearing)],
            responses,
            entries).ShouldBeNull();
    }

    [Test]
    public async Task No_log_line_or_answer_of_the_voice_routes_holds_the_text_the_key_the_address_or_the_service_words()
    {
        await TestDatabase.ResetAsync();
        _host.Services.GetRequiredService<SpeechModelInstallStatus>().AllReady();
        _host.Logs.Clear();
        (await _host.Client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var responses = new List<string>();

        _recognition = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(TestWav.Pcm16Mono()) };
        var spoken = await SpeakAsync();
        spoken.StatusCode.ShouldBe(HttpStatusCode.OK);
        _recognition = () => Json(HttpStatusCode.InternalServerError, $"{{\"error\":\"{ServiceWords}{TextMarker}\"}}");
        responses.Add(await (await SpeakAsync()).Content.ReadAsStringAsync());
        _recognition = () => throw new HttpRequestException(ServiceWords + TextMarker + ServiceHost);
        responses.Add(await (await SpeakAsync()).Content.ReadAsStringAsync());
        responses.Add(await _host.Client.GetStringAsync(VoicePath));
        _recognition = () => Json(HttpStatusCode.OK, "{\"data\":[{\"id\":\"" + ServiceWords + "\"}]}");
        responses.Add(await _host.Client.GetStringAsync(VoicePath));

        var entries = _host.Logs.Entries.Where(entry => !LoggingExempt.Contains(entry.Category)).ToList();
        entries.Count(entry => entry.Template == SpeechSynthesisDurationLog.Message).ShouldBe(3);
        SecretLeakScan.FindLeak(
            [("key", ServiceKey), ("address", ServiceHost), ("service words", ServiceWords), ("spoken text", TextMarker)],
            [],
            responses,
            entries).ShouldBeNull();
    }

    [Test]
    public async Task No_outcome_leaks_the_text_the_service_words_or_the_address()
    {
        var logs = new LogCapture();
        var outcomes = new List<Func<CapturedSttRequest, HttpResponseMessage>>
        {
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(TestWav.Pcm16Mono()) },
            _ => SpeechBusy(),
            _ => Json(HttpStatusCode.InternalServerError, "{\"error\":{\"message\":\"" + ServiceWords + TextMarker + "\"}}"),
            _ => Json(HttpStatusCode.ServiceUnavailable, "{\"error\":{\"code\":\"model_not_installed\",\"message\":\"" + ServiceWords + "\"}}"),
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(ModelWords + TextMarker) },
            _ => throw new HttpRequestException(ServiceWords + TextMarker + ServiceHost),
            _ => throw new InvalidOperationException(ServiceWords + TextMarker),
        };
        var answerBodies = new List<string>();

        foreach (var outcome in outcomes)
        {
            var result = await SynthesizeAsync(outcome, logs);

            answerBodies.Add(JsonSerializer.Serialize(result.Failure is { } failure ? new SpeechFailure(failure) : (object)new { ok = true }));
            result.ToString().ShouldNotContain(TextMarker);
        }

        var everything = string.Join("\n", logs.AllText.Concat(answerBodies));
        everything.ShouldNotBeEmpty();
        foreach (var marker in new[] { TextMarker, ServiceWords, ModelWords, ServiceHost })
        {
            everything.ShouldNotContain(marker);
        }

        logs.Exceptions.ShouldBeEmpty();
        logs.ErrorCount.ShouldBe(0);
        logs.Entries.Count(entry => entry.Template == SpeechSynthesisDurationLog.Message).ShouldBe(outcomes.Count);
    }

    [Test]
    public void The_input_the_result_and_the_status_never_print_the_text_or_the_audio()
    {
        var input = new SpeechSynthesisInput { Text = TextMarker, Language = "de" };

        $"{input}".ShouldNotContain(TextMarker);
        SpeechSynthesisResult.Synthesized(Encoding.ASCII.GetBytes(TextMarker)).ToString().ShouldNotContain(TextMarker);
        SpeechSynthesisResult.Failed(SpeechFailureKind.Busy, 5).ToString().ShouldNotContain(TextMarker);
        new VoiceStatus(false, SpeechFailureKind.Unreachable, true, "supertonic:F1", SpeechModelInstallState.Ready).ToString()
            .ShouldNotContain(TextMarker);
    }

    private static async Task<SpeechSynthesisResult> SynthesizeAsync(Func<CapturedSttRequest, HttpResponseMessage> respond, LogCapture logs)
    {
        var service = new FakeLocalSttService((captured, _) => Task.FromResult(respond(captured)));
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LocalSttContract.HttpClientName)
            .Returns(_ => new HttpClient(service, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan });
        var repository = new FakeSpeechSettingsRepository { Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.LocalStt } };
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero));
        var client = new LocalTtsClient(factory, new CapturingLogger<LocalTtsClient>(logs), time);
        var synthesis = new SpeechSynthesisService(
            repository,
            TestSpeechTarget.Create($"https://{ServiceHost}/"),
            client,
            ReadyModels.Create(),
            new SpokenTextPreparer(new NoSpokenTextFilter()),
            new CapturingLogger<SpeechSynthesisService>(logs),
            time);

        try
        {
            return await synthesis.SynthesizeAsync(TextMarker + " bleibt hier.", "de", CancellationToken.None);
        }
        catch (InvalidOperationException)
        {
            return SpeechSynthesisResult.Failed(SpeechFailureKind.Unreachable);
        }
    }

    private Task<HttpResponseMessage> SpeakAsync() =>
        _host.Client.PostAsync(
            SynthesizePath,
            new StringContent(JsonSerializer.Serialize(new { text = TextMarker + " bleibt hier.", language = "de" }), Encoding.UTF8, "application/json"));

    private static HttpResponseMessage SpeechBusy()
    {
        var response = Json(HttpStatusCode.TooManyRequests, "{\"error\":{\"code\":\"busy\",\"message\":\"" + ServiceWords + "\"}}");
        response.Headers.TryAddWithoutValidation("Retry-After", "5");
        return response;
    }

    private void UseModel(FakeCorrectionModel model) =>
        _resolver.ResolveAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<ISpeechCorrectionModel?>(model));

    private async Task<string> TranscribeAsync()
    {
        var content = new ByteArrayContent(TestWav.Pcm16Mono(marker: AudioMarker));
        content.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        var response = await _host.Client.PostAsync(TranscribePath, content);
        return await response.Content.ReadAsStringAsync();
    }

    private static async Task AddGlossaryEntryAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var now = DateTime.UtcNow;
        context.Set<SpeechGlossaryEntry>().Add(new SpeechGlossaryEntry
        {
            Id = Guid.NewGuid(), Term = Term, Mishearings = [Mishearing], CreatedUtc = now, UpdatedUtc = now,
        });
        await context.SaveChangesAsync();
    }

    private static string Completion(string content) =>
        $"{{\"choices\":[{{\"finish_reason\":\"stop\",\"message\":{{\"content\":\"{content}\"}}}}],\"usage\":{{\"prompt_tokens\":10,\"completion_tokens\":5}}}}";

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
