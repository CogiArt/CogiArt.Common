// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net;
using System.Text;
using Klacks.Common.Api.Speech.Cleanup;
using Klacks.Common.Api.Speech.Cloud;
using Klacks.Common.Api.Speech.Correction;
using Klacks.Common.Api.Speech.Glossary;
using Klacks.Common.Api.Speech.Settings;
using Klacks.Common.Api.Speech.Status;
using Klacks.Common.Api.Speech.Stt;
using Klacks.Common.Api.Speech.Transcription;
using Klacks.Common.Api.Tests.Integration;
using Klacks.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;

namespace Klacks.Common.Api.Tests.Api;

/// <summary>
/// No log line of a transcription contains the transcript, a glossary term, the audio, the key, the address of a service or a service's
/// words: on the local and the cloud path, with the cleanup and the AI correction switched on, for a success, a refused cleanup, a
/// failing correction and a failing recognition, with every category at Trace. The answers carry neither the key, the address, the
/// audio nor the words of a service. The duration line is written each time.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechLogLeakTests
{
    private const string TranscribePath = "/api/speech/transcribe?language=de&correct=true";
    private const string SettingsPath = "/api/speech/settings";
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
