// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// Speech synthesis on a host like an including app's (with an app filter for the spoken text) and a fake local speech service
/// behind the client: one sentence comes back as audio; what is forwarded to the configured address (the prepared text, the stored
/// voice, no key, no Origin although the browser sent one); every refusal in its order (415, 413 by length and chunked, 400 for
/// language, length, a text that grows beyond the limit once prepared and a broken body); 204 for markup only; 409, 429 (Retry-After)
/// and 502 with the kind of failure and never the service's words; the route works with the switch off and with nothing stored (the
/// defaults apply); and that the text never reaches a log. The session, the guard header and cross-site checks are the app's policy
/// and tested there.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechSynthesizeEndpointTests
{
    private const string SynthesizePath = "/api/speech/synthesize";
    private const string SettingsPath = "/api/speech/settings";
    private const string ServiceAddress = "https://stt.example.org:8443/base/";
    private const string EngineWords = "engine-words-never-shown-2b9c";
    private const string TextMarker = "sentence-marker-9a30";
    private const string ErrorsProperty = "errors";
    private const int OneByteOver = 1;
    private const int CdSampleRate = 44100;

    private static readonly string[] TraceCategories =
        ["Microsoft", "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "System.Net.Http", "Klacks"];

    private static readonly string[] LoggingExempt = ["Microsoft.AspNetCore.Hosting.Diagnostics"];

    private static readonly byte[] Audio = TestWav.Build(TestWav.PcmFormat, 1, CdSampleRate, 16);

    private Func<CapturedSttRequest, Task<HttpResponseMessage>> _answer = null!;
    private FakeLocalSttService _service = null!;
    private TestHost _host = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _service = new FakeLocalSttService((request, _) => _answer(request));
        _host = await TestHost.StartSpeechAsync(
            speech => speech.LocalSttUrl = ServiceAddress,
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
                services.AddScoped<ISpokenTextFilter>(_ => new FakeSpokenTextFilter(FakeSpokenTextFilter.LongWithheld));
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
        _host.Logs.Clear();
        _host.Services.GetRequiredService<SpeechModelInstallStatus>().AllReady();
        _service.Clear();
        _answer = _ => Task.FromResult(Wav());
    }

    [Test]
    public async Task A_sentence_comes_back_as_audio_wav()
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe(SpeechRules.WavMediaType);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(Audio);
    }

    [TestCase("de")]
    [TestCase("en")]
    [TestCase("fr")]
    [TestCase("it")]
    public async Task The_prepared_text_the_voice_and_the_language_are_forwarded_without_a_key_and_without_origin(string language)
    {
        await ConfigureAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, SynthesizePath) { Content = JsonBody("**Hallo** NAME-0001.", language) };
        request.Headers.Add("Origin", "http://localhost");
        request.Headers.Add("Referer", "http://127.0.0.1:5080/notes");

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var forwarded = _service.Requests.Single();
        forwarded.Method.ShouldBe(HttpMethod.Post);
        forwarded.Uri.ShouldBe(new Uri(ServiceAddress + "v1/audio/speech"));
        forwarded.Authorization.ShouldBeNull();
        foreach (var name in new[] { "Origin", "Cookie", "Referer", "X-Requested-With" })
        {
            forwarded.HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }

        using var body = JsonDocument.Parse(forwarded.Body!);
        body.RootElement.GetProperty("input").GetString().ShouldBe($"Hallo {FakeSpokenTextFilter.LongWithheld}.");
        body.RootElement.GetProperty("voice").GetString().ShouldBe("supertonic:F1");
        body.RootElement.GetProperty("language").GetString().ShouldBe(language);
    }

    [Test]
    public async Task The_route_works_with_the_switch_off()
    {
        await ConfigureAsync();
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", spokenReplies = false, replyVoice = "supertonic:M2" })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Eine Probe.", "de"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(_service.Requests.Single().Body!);
        body.RootElement.GetProperty("voice").GetString().ShouldBe("supertonic:M2");
    }

    [Test]
    public async Task Engine_none_is_409_not_configured_and_nothing_is_sent()
    {
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "None" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.Conflict, "NotConfigured");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Nothing_stored_speaks_with_the_default_voice_at_the_configured_address()
    {
        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var forwarded = _service.Requests.Single();
        forwarded.Uri.ShouldBe(new Uri(ServiceAddress + "v1/audio/speech"));
        using var body = JsonDocument.Parse(forwarded.Body!);
        body.RootElement.GetProperty("voice").GetString().ShouldBe("supertonic:F1");
    }

    [Test]
    public async Task Only_markup_is_204_and_nothing_is_sent()
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, JsonBody("---", "de"));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Voice_not_installed_is_409_with_its_kind()
    {
        await ConfigureAsync();
        _answer = _ => Task.FromResult(Json(HttpStatusCode.ServiceUnavailable, "{\"error\":{\"code\":\"model_not_installed\",\"message\":\"" + EngineWords + "\"}}"));

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.Conflict, "VoiceNotInstalled");
    }

    [TestCase(SpeechModelInstallState.Installing, "ModelsInstalling")]
    [TestCase(SpeechModelInstallState.FailedWillRetry, "ModelsInstallRetrying")]
    [TestCase(SpeechModelInstallState.NeedsAdminKey, "ModelsInstallNeedsAdminKey")]
    [TestCase(SpeechModelInstallState.Refused, "ModelsInstallRefused")]
    public async Task A_missing_voice_while_the_models_are_installed_is_409_with_that_kind(SpeechModelInstallState state, string kind)
    {
        await ConfigureAsync();
        _host.Services.GetRequiredService<SpeechModelInstallStatus>().NoneYet(state);
        _answer = _ => Task.FromResult(Json(HttpStatusCode.ServiceUnavailable, "{\"error\":{\"code\":\"model_not_installed\"}}"));

        await ShouldBeFailureAsync(await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de")), HttpStatusCode.Conflict, kind);
    }

    [TestCase("5", "5")]
    [TestCase("1000000", "3600")]
    public async Task Busy_is_429_with_retry_after(string sent, string expected)
    {
        await ConfigureAsync();
        _answer = _ => Task.FromResult(Busy(sent));

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.TooManyRequests, "Busy");
        response.Headers.GetValues("Retry-After").Single().ShouldBe(expected);
    }

    [Test]
    public async Task A_busy_voice_answers_429_with_retry_after_and_kind_busy()
    {
        await ConfigureAsync();
        _answer = _ => Task.FromResult(Busy("5"));

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.TooManyRequests, "Busy");
        response.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(5));
        _service.Requests.Count.ShouldBe(1);
    }

    [TestCase(HttpStatusCode.InternalServerError, "Refused")]
    [TestCase(HttpStatusCode.Unauthorized, "Refused")]
    public async Task Other_errors_are_502_with_the_kind(HttpStatusCode status, string kind)
    {
        await ConfigureAsync();
        _answer = _ => Task.FromResult(Json(status, "{\"error\":{\"message\":\"" + EngineWords + "\"}}"));

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.BadGateway, kind);
    }

    [Test]
    public async Task No_answer_is_502_unreachable_and_no_answer_body_contains_the_text_or_the_stt_message()
    {
        await ConfigureAsync();
        _answer = _ => throw new HttpRequestException(EngineWords + TextMarker);

        var response = await _client.PostAsync(SynthesizePath, JsonBody(TextMarker + " bleibt hier.", "de"));

        await ShouldBeFailureAsync(response, HttpStatusCode.BadGateway, "Unreachable");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(TextMarker);
    }

    [TestCase("xx")]
    [TestCase("DE")]
    [TestCase("")]
    public async Task A_language_outside_de_en_fr_it_is_400_and_nothing_is_sent(string language)
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, JsonBody("Hallo Welt.", language));

        await ShouldBeRefusedWithAsync(response, "Language");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Text_over_400_characters_is_400_and_the_limit_itself_is_accepted()
    {
        await ConfigureAsync();

        var over = await _client.PostAsync(SynthesizePath, JsonBody(new string('a', SpeechSynthesisRules.MaxTextChars + OneByteOver), "de"));
        var atLimit = await _client.PostAsync(SynthesizePath, JsonBody(new string('a', SpeechSynthesisRules.MaxTextChars), "de"));

        await ShouldBeRefusedWithAsync(over, "Text");
        atLimit.StatusCode.ShouldBe(HttpStatusCode.OK);
        _service.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_text_within_the_limit_that_grows_beyond_it_once_it_is_prepared_is_400_and_nothing_is_sent()
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, JsonBody(FakeSpokenTextFilter.TextThatGrowsBeyondTheLimit, "de"));

        await ShouldBeRefusedWithAsync(response, "Text");
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(ErrorsProperty);
        errors.GetProperty("Text")[0].GetString().ShouldBe("The field Text is too long once it is prepared for the voice.");
        _service.Requests.Count.ShouldBe(0);
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task A_blank_text_is_400(string text)
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, JsonBody(text, "de"));

        await ShouldBeRefusedWithAsync(response, "Text");
    }

    [TestCase("not json")]
    [TestCase("[]")]
    [TestCase("{\"text\":5}")]
    [TestCase("null")]
    public async Task A_broken_body_is_400_with_the_body_key_and_never_echoed(string body)
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, new StringContent(body, Encoding.UTF8, "application/json"));

        await ShouldBeRefusedWithAsync(response, "$");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(body.Length > 4 ? body : "never-matches");
        _service.Requests.ShouldBeEmpty();
    }

    [TestCase("text/plain")]
    [TestCase("application/problem+json")]
    public async Task Not_json_is_415(string mediaType)
    {
        await ConfigureAsync();

        var response = await _client.PostAsync(SynthesizePath, new StringContent("{\"text\":\"a\",\"language\":\"de\"}", Encoding.UTF8, mediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_body_over_4_kb_is_413_and_nothing_is_sent()
    {
        await ConfigureAsync();
        var body = $"{{\"text\":\"{new string('a', SpeechSynthesisRules.MaxBodyBytes)}\",\"language\":\"de\"}}";

        var response = await _client.PostAsync(SynthesizePath, new StringContent(body, Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_chunked_body_over_4_kb_is_413_and_nothing_is_sent()
    {
        await ConfigureAsync();
        var body = $"{{\"text\":\"{new string('a', SpeechSynthesisRules.MaxBodyBytes)}\",\"language\":\"de\"}}";
        var content = new ChunkedByteContent(Encoding.UTF8.GetBytes(body));
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        using var request = new HttpRequestMessage(HttpMethod.Post, SynthesizePath) { Content = content };
        request.Headers.TransferEncodingChunked = true;

        var response = await _client.SendAsync(request);

        request.Content.Headers.ContentLength.ShouldBeNull();
        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public void The_route_carries_the_server_body_limit()
    {
        var route = _host.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(endpoint => endpoint.RoutePattern.RawText == SynthesizePath.TrimStart('/'));

        route.Metadata.GetMetadata<IRequestSizeLimitMetadata>()!.MaxRequestBodySize.ShouldBe(SpeechSynthesisRules.MaxBodyBytes);
    }

    [Test]
    public async Task The_text_and_the_marker_never_reach_a_log_or_an_answer_also_with_every_category_at_trace()
    {
        await ConfigureAsync();

        var ok = await _client.PostAsync(SynthesizePath, JsonBody(TextMarker + " bleibt hier.", "de"));
        _answer = _ => throw new HttpRequestException(EngineWords + TextMarker);
        var failed = await _client.PostAsync(SynthesizePath, JsonBody(TextMarker + " bleibt hier.", "de"));
        await _client.PostAsync(SynthesizePath, JsonBody(new string('x', SpeechSynthesisRules.MaxTextChars) + TextMarker, "de"));

        var entries = _host.Logs.Entries.Where(entry => !LoggingExempt.Contains(entry.Category)).ToList();
        entries.ShouldNotBeEmpty();
        var responses = new[] { await failed.Content.ReadAsStringAsync() };
        ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        SecretLeakScan.FindLeak(
            [("sentence marker", TextMarker), ("service words", EngineWords), ("address", "stt.example.org")],
            [],
            responses,
            entries).ShouldBeNull();
    }

    private static StringContent JsonBody(string text, string language) =>
        new(JsonSerializer.Serialize(new { text, language }), Encoding.UTF8, "application/json");

    private static HttpResponseMessage Wav() => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Audio) };

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Busy(string retryAfter)
    {
        var busy = Json(HttpStatusCode.TooManyRequests, "{\"error\":{\"code\":\"busy\",\"message\":\"" + EngineWords + "\"}}");
        busy.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
        return busy;
    }

    private async Task ConfigureAsync() =>
        (await _client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private static async Task ShouldBeFailureAsync(HttpResponseMessage response, HttpStatusCode status, string kind)
    {
        response.StatusCode.ShouldBe(status);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(EngineWords);
        var body = JsonDocument.Parse(text).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["kind"]);
        body.GetProperty("kind").GetString().ShouldBe(kind);
    }

    private static async Task ShouldBeRefusedWithAsync(HttpResponseMessage response, string key)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty(ErrorsProperty);
        errors.EnumerateObject().Select(property => property.Name).ShouldContain(key);
    }
}
