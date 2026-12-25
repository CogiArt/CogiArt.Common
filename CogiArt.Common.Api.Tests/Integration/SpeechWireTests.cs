// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// What really leaves the process when a recording is transcribed, with the real endpoint, the real service and the real client and a
/// recorder in front of every named HTTP client of the host: exactly one request, to the configured address and the transcription route
/// (also with the cleanup switched on and a cleanup address configured, as long as the caller does not ask for the correction); its
/// body holds the audio byte for byte, the language and the model; no Origin, cookie, referer or guard header is forwarded although the
/// browser sent them. A spoken sentence likewise leaves as exactly one request to the speech route of the configured address (any
/// host, no loopback rule), its body holds the text as prepared by the app's filter and no token, and no browser header is forwarded.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechWireTests
{
    private const string TranscribePath = "/api/speech/transcribe";
    private const string SynthesizePath = "/api/speech/synthesize";
    private const string SettingsPath = "/api/speech/settings";
    private const string ServiceAddress = "http://192.168.50.7:5095/";
    private const string CleanupAddress = "http://192.168.50.8:8090/";

    private static readonly string[] BrowserHeaders = ["Origin", "Cookie", "Referer", "X-Requested-With", "Sec-Fetch-Site"];

    private readonly ConcurrentQueue<(HttpMethod Method, Uri Uri)> _outbound = [];
    private FakeLocalSttService _service = null!;
    private TestHost _host = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _service = FakeLocalSttService.LikeTheService();
        _host = await TestHost.StartSpeechAsync(
            speech =>
            {
                speech.LocalSttUrl = ServiceAddress;
                speech.CleanupUrl = CleanupAddress;
            },
            services =>
            {
                services.AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _service);
                services.AddScoped<ISpokenTextFilter>(_ => new FakeSpokenTextFilter());
                services.ConfigureAll<HttpClientFactoryOptions>(options =>
                    options.HttpMessageHandlerBuilderActions.Add(builder =>
                        builder.AdditionalHandlers.Add(new OutboundRecordingHandler(_outbound, LeaveNothingForOtherHosts))));
            });
        _client = _host.Client;
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await _host.DisposeAsync();
        _service.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _host.Services.GetRequiredService<SpeechModelInstallStatus>().AllReady();
        _outbound.Clear();
        _service.Clear();
    }

    [Test]
    public async Task The_only_outbound_request_goes_to_the_configured_address_of_another_machine()
    {
        var response = await TranscribeAsync(TestWav.Pcm16Mono());

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var request = _outbound.ToArray().ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Post);
        request.Uri.ShouldBe(new Uri(ServiceAddress + "v1/audio/transcriptions"));
    }

    [Test]
    public async Task The_outbound_body_holds_the_audio_the_language_and_the_model()
    {
        var wav = TestWav.Pcm16Mono(marker: "wire-audio-5a");

        await TranscribeAsync(wav, "fr");

        var parts = _service.Requests.Single().Parts;
        parts.Single(part => part.Name == "file").Bytes.ShouldBe(wav);
        Encoding.UTF8.GetString(parts.Single(part => part.Name == "language").Bytes).ShouldBe("fr");
        Encoding.UTF8.GetString(parts.Single(part => part.Name == "model").Bytes).ShouldBe(SpeechModelIds.Recognition);
    }

    [Test]
    public async Task No_origin_cookie_or_guard_header_is_forwarded()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{TranscribePath}?language=de") { Content = Wav(TestWav.Pcm16Mono()) };
        request.Headers.Add("Origin", "http://localhost");
        request.Headers.Add("Referer", "http://127.0.0.1:5080/notes");
        request.Headers.Add("Cookie", "session=browser-cookie-marker");
        request.Headers.Add("X-Requested-With", "fetch");

        (await _client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var received = _service.Requests.Single();
        foreach (var name in BrowserHeaders)
        {
            received.HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }

        received.Authorization.ShouldBeNull();
    }

    [Test]
    public async Task The_microphone_test_asks_no_cleanup_service_although_the_cleanup_is_switched_on()
    {
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", cleanup = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await TranscribeAsync(TestWav.Pcm16Mono());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["correction"].ShouldBe(SpeechCorrectionOutcomes.Skipped);
        _outbound.ToArray().ShouldHaveSingleItem().Uri.ShouldBe(new Uri(ServiceAddress + "v1/audio/transcriptions"));
    }

    [Test]
    public async Task The_only_outbound_request_of_a_synthesis_goes_to_the_configured_address()
    {
        var response = await SpeakAsync("Guten Tag zusammen.", "de");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(FakeLocalSttService.SpokenWav);
        var request = _outbound.ToArray().ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Post);
        request.Uri.ShouldBe(new Uri(ServiceAddress + "v1/audio/speech"));
        _service.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task The_outbound_body_of_a_synthesis_holds_the_prepared_text_and_no_token()
    {
        await SpeakAsync("**Wichtig:** NAME-0001 schrieb an [NAME-0001](https://example.com/x).", "de");

        using var document = JsonDocument.Parse(_service.Requests.Single().Body!);
        var input = document.RootElement.GetProperty("input").GetString()!;
        input.ShouldBe("Wichtig: unknown schrieb an unknown.");
        foreach (var forbidden in new[] { "NAME", "0001", "**", "[", "](" })
        {
            input.ShouldNotContain(forbidden, Case.Insensitive);
        }
    }

    [Test]
    public async Task A_synthesis_forwards_no_origin_cookie_or_guard_header()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SynthesizePath)
        {
            Content = new StringContent("{\"text\":\"Hallo Welt.\",\"language\":\"de\"}", Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Origin", "http://localhost");
        request.Headers.Add("Referer", "http://127.0.0.1:5080/notes");
        request.Headers.Add("Cookie", "session=browser-cookie-marker");
        request.Headers.Add("X-Requested-With", "fetch");

        (await _client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var received = _service.Requests.Single();
        foreach (var name in BrowserHeaders)
        {
            received.HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }

        received.Authorization.ShouldBeNull();
    }

    private Task<HttpResponseMessage> SpeakAsync(string text, string language) =>
        _client.PostAsync(SynthesizePath, new StringContent(JsonSerializer.Serialize(new { text, language }), Encoding.UTF8, "application/json"));

    private static HttpResponseMessage? LeaveNothingForOtherHosts(HttpRequestMessage request) =>
        request.RequestUri!.AbsoluteUri.StartsWith(ServiceAddress, StringComparison.Ordinal)
            ? null
            : new HttpResponseMessage(HttpStatusCode.InternalServerError);

    private Task<HttpResponseMessage> TranscribeAsync(byte[] wav, string language = "de") =>
        _client.PostAsync($"{TranscribePath}?language={language}", Wav(wav));

    private static ByteArrayContent Wav(byte[] body)
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        return content;
    }
}
