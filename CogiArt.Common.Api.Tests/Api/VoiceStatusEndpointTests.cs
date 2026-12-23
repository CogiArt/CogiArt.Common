// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// The voice status route with a fake local speech service behind the client: with nothing stored the service is asked with the
/// defaults; ready when the service lists the voice model (also with the switch for spoken replies off, which is part of the answer),
/// voice not installed, unreachable, refused, not configured with speech off, the installation named while it runs; no key is ever
/// sent; only the list of models is asked (the voice check and the refreshed inventory), never the voice itself.
/// </summary>
[TestFixture]
[NonParallelizable]
public class VoiceStatusEndpointTests
{
    private const string VoicePath = "/api/speech/voice";
    private const string SettingsPath = "/api/speech/settings";
    private const string ServiceAddress = "http://127.0.0.1:5297/base/";
    private const string EngineWords = "engine-words-never-shown-4d6e";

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
            services => services.AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _service));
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
        _service.Clear();
        Models.AllReady();
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, ModelsWith("supertonic-3-int8")));
    }

    [Test]
    public async Task Nothing_stored_asks_the_configured_service_with_the_defaults_and_without_a_key()
    {
        var status = await GetAsync();

        AssertStatus(status, true, null, true, "supertonic:F1");
        _service.Requests.ShouldNotBeEmpty();
        _service.Requests.ShouldAllBe(request => request.Uri == new Uri(ServiceAddress + "v1/models") && request.Authorization == null);
    }

    [Test]
    public async Task With_speech_off_it_is_not_configured_and_the_service_is_not_asked()
    {
        await ConfigureAsync(new { engine = "None" });

        AssertStatus(await GetAsync(), false, "NotConfigured", true, "supertonic:F1");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_service_that_lists_the_voice_is_ready_also_with_the_switch_off()
    {
        await ConfigureAsync(new { engine = "LocalStt", spokenReplies = false, replyVoice = "supertonic:F5" });

        var status = await GetAsync();

        AssertStatus(status, true, null, false, "supertonic:F5");
        _service.Requests.ShouldAllBe(request => request.Uri == new Uri(ServiceAddress + "v1/models"));
    }

    [Test]
    public async Task A_service_without_the_voice_is_not_ready_voice_not_installed()
    {
        await ConfigureAsync(new { engine = "LocalStt" });
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, ModelsWith("parakeet")));

        AssertStatus(await GetAsync(), false, "VoiceNotInstalled", true, "supertonic:F1");
    }

    [Test]
    public async Task A_service_that_does_not_answer_is_unreachable_and_its_words_never_come_back()
    {
        await ConfigureAsync(new { engine = "LocalStt" });
        _answer = _ => throw new HttpRequestException(EngineWords);

        var response = await _client.GetAsync(VoicePath);

        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(EngineWords);
        AssertStatus(JsonDocument.Parse(text).RootElement, false, "Unreachable", true, "supertonic:F1");
    }

    [Test]
    public async Task A_service_that_answers_an_error_is_refused()
    {
        await ConfigureAsync(new { engine = "LocalStt" });
        _answer = _ => Task.FromResult(Json(HttpStatusCode.Unauthorized, "{\"error\":\"" + EngineWords + "\"}"));

        var response = await _client.GetAsync(VoicePath);

        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(EngineWords);
        AssertStatus(JsonDocument.Parse(text).RootElement, false, "Refused", true, "supertonic:F1");
    }

    [TestCase(SpeechModelInstallState.Installing, "ModelsInstalling", "Installing")]
    [TestCase(SpeechModelInstallState.FailedWillRetry, "ModelsInstallRetrying", "FailedWillRetry")]
    public async Task A_missing_voice_while_the_models_are_installed_names_the_installation(
        SpeechModelInstallState state, string reason, string models)
    {
        await ConfigureAsync(new { engine = "LocalStt" });
        Models.NoneYet(state);
        _answer = _ => Task.FromResult(Json(HttpStatusCode.OK, ModelsWith("parakeet")));

        var status = await GetAsync();

        AssertStatus(status, false, reason, true, "supertonic:F1", models);
    }

    private SpeechModelInstallStatus Models => _host.Services.GetRequiredService<SpeechModelInstallStatus>();

    private static string ModelsWith(string id) => "{\"object\":\"list\",\"data\":[{\"id\":\"" + id + "\"}]}";

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Test]
    public async Task The_switch_for_reading_aloud_is_set_on_its_own_and_read_back()
    {
        (await _client.PutAsJsonAsync(VoicePath + "/spoken-replies", new { spokenReplies = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await GetAsync()).GetProperty("spokenReplies").GetBoolean().ShouldBeFalse();
        (await _client.PutAsJsonAsync(VoicePath + "/spoken-replies", new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task ConfigureAsync(object settings) =>
        (await _client.PutAsJsonAsync(SettingsPath, settings)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private async Task<JsonElement> GetAsync()
    {
        var response = await _client.GetAsync(VoicePath);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static void AssertStatus(
        JsonElement body, bool ready, string? reason, bool spokenReplies, string voice, string models = "Ready")
    {
        body.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["ready", "reason", "spokenReplies", "replyVoice", "models"], ignoreOrder: true);
        body.GetProperty("models").GetString().ShouldBe(models);
        body.GetProperty("ready").GetBoolean().ShouldBe(ready);
        if (reason is null)
        {
            body.GetProperty("reason").ValueKind.ShouldBe(JsonValueKind.Null);
        }
        else
        {
            body.GetProperty("reason").GetString().ShouldBe(reason);
        }

        body.GetProperty("spokenReplies").GetBoolean().ShouldBe(spokenReplies);
        body.GetProperty("replyVoice").GetString().ShouldBe(voice);
    }
}
