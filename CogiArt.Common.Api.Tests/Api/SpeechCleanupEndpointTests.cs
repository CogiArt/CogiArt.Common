// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using System.Text;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// The local cleanup through the real route: with a configured cleanup service and the switch on, the assistant bar
/// (<c>correct=true</c>) gets the cleaned text and the text before it; the microphone test (without <c>correct</c>) never reaches the
/// service; a refusal of the guard, a failure of the service and the switch off all answer exactly the text without the cleanup.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechCleanupEndpointTests
{
    private const string SpeechAddress = "https://stt.example.org:8443/base/";
    private const string CleanupAddress = "http://127.0.0.1:18435/";
    private const string TranscribePath = "/api/speech/transcribe";
    private const string SettingsPath = "/api/speech/settings";
    private const string Heard = "Ähm, setz das Intervall auf 15, nee, auf 30 Minuten.";
    private const string Cleaned = "Setz das Intervall auf 30 Minuten.";

    private FakeLocalSttService _speech = null!;
    private FuncHttpMessageHandler _cleanup = null!;
    private Func<Task<HttpResponseMessage>> _cleanupAnswer = null!;
    private TestHost _host = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _speech = new FakeLocalSttService((_, _) => Task.FromResult(Json($"{{\"text\":\"{Heard}\"}}")));
        _cleanup = new FuncHttpMessageHandler((_, _) => _cleanupAnswer());
        _host = await TestHost.StartSpeechAsync(
            speech =>
            {
                speech.LocalSttUrl = SpeechAddress;
                speech.CleanupUrl = CleanupAddress;
            },
            services =>
            {
                services.AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _speech);
                services.AddHttpClient(LocalCleanupContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _cleanup);
            });
        _client = _host.Client;
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await _host.DisposeAsync();
        _speech.Dispose();
        _cleanup.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _host.Services.GetRequiredService<SpeechModelInstallStatus>().AllReady();
        _cleanup.Requests.Clear();
        _cleanupAnswer = () => Task.FromResult(Completion(Cleaned));
    }

    [Test]
    public async Task The_assistant_bar_gets_the_cleaned_text_and_the_text_before_it()
    {
        await SwitchAsync(cleanup: true);

        var body = await TranscribeAsync(correct: true);

        body.GetProperty("text").GetString().ShouldBe(Cleaned);
        body.GetProperty("beforeCleanup").GetString().ShouldBe(Heard);
        body.GetProperty("correction").GetString().ShouldBe(SpeechCorrectionOutcomes.Corrected);
        _cleanup.Requests.ShouldHaveSingleItem().RequestUri.ShouldBe(new Uri(CleanupAddress + "v1/chat/completions"));
    }

    [Test]
    public async Task The_microphone_test_never_reaches_the_cleanup_service()
    {
        await SwitchAsync(cleanup: true);

        var body = await TranscribeAsync(correct: false);

        body.GetProperty("text").GetString().ShouldBe(Heard);
        body.TryGetProperty("beforeCleanup", out _).ShouldBeFalse();
        body.GetProperty("correction").GetString().ShouldBe(SpeechCorrectionOutcomes.Skipped);
        _cleanup.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task With_the_switch_off_by_default_nothing_goes_to_the_cleanup_service()
    {
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", aiCorrection = false })).EnsureSuccessStatusCode();

        (await TranscribeAsync(correct: true)).GetProperty("text").GetString().ShouldBe(Heard);

        _cleanup.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_cleanup_the_guard_refuses_answers_the_text_as_without_the_cleanup()
    {
        _cleanupAnswer = () => Task.FromResult(Completion("Setz das Intervall auf 15 Minuten."));
        await SwitchAsync(cleanup: true);

        var body = await TranscribeAsync(correct: true);

        body.GetProperty("text").GetString().ShouldBe(Heard);
        body.TryGetProperty("beforeCleanup", out _).ShouldBeFalse();
        body.GetProperty("correction").GetString().ShouldBe(SpeechCorrectionOutcomes.UncorrectedError);
    }

    [Test]
    public async Task A_failing_cleanup_service_answers_the_text_as_without_the_cleanup()
    {
        _cleanupAnswer = () => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        await SwitchAsync(cleanup: true);

        var body = await TranscribeAsync(correct: true);
        body.GetProperty("text").GetString().ShouldBe(Heard);
        body.GetProperty("correction").GetString().ShouldBe(SpeechCorrectionOutcomes.UncorrectedError);
    }

    [Test]
    public async Task The_settings_say_the_service_is_ready_when_its_health_check_succeeds()
    {
        _cleanupAnswer = () => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));

        var settings = JsonDocument.Parse(await _client.GetStringAsync(SettingsPath)).RootElement;

        settings.GetProperty("cleanupService").GetString().ShouldBe(nameof(SpeechCleanupServiceState.Ready));
    }

    private async Task SwitchAsync(bool cleanup) =>
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", aiCorrection = false, cleanup })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

    private async Task<JsonElement> TranscribeAsync(bool correct)
    {
        var content = new ByteArrayContent(TestWav.Pcm16Mono());
        content.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        var response = await _client.PostAsync($"{TranscribePath}?language=de{(correct ? "&correct=true" : string.Empty)}", content);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private static HttpResponseMessage Completion(string text) =>
        Json(JsonSerializer.Serialize(new
        {
            choices = new[] { new { finish_reason = "stop", message = new { content = text } } },
            usage = new { prompt_tokens = 150, completion_tokens = 12 },
        }));

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, System.Net.Mime.MediaTypeNames.Application.Json) };
}
