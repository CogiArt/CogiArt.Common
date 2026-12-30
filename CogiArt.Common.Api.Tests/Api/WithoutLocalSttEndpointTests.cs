// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// The speech routes of an app without a local speech service: the settings say that no local model is offered and name the first
/// usable cloud model, the status never reports the (closed) local address as unreachable, the voice is not available and a synthesis
/// answers 409 <c>NoLocalService</c>; a local model is refused with 400.
/// </summary>
[TestFixture]
[NonParallelizable]
public class WithoutLocalSttEndpointTests
{
    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _host = await TestHost.StartSpeechAsync(
            speech => speech.LocalSttAvailable = false,
            services => services.AddScoped<ICloudSpeechProviderSource>(_ => new FakeCloudSpeechProviderSource(CloudSpeechModels.GroqProviderId)));
    }

    [OneTimeTearDown]
    public ValueTask OneTimeTearDown() => _host.DisposeAsync();

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_settings_offer_no_local_model_name_the_usable_cloud_model_and_take_none_by_themselves()
    {
        var settings = await ReadAsync("/api/speech/settings");

        settings.GetProperty("localModelsAvailable").GetBoolean().ShouldBeFalse();
        settings.GetProperty("engine").GetString().ShouldBe("None");
        settings.GetProperty("usableCloudModels").EnumerateArray().Select(model => model.GetString()).ShouldBe([SpeechModelIdsOf(CloudSpeechModels.GroqProviderId)]);
        settings.GetProperty("spokenReplies").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_status_is_ready_with_a_cloud_model_the_owner_chose_and_never_unreachable()
    {
        (await ReadAsync("/api/speech/status")).GetProperty("ready").GetBoolean().ShouldBeFalse();

        var chosen = await _host.Client.PutAsJsonAsync(
            "/api/speech/settings", new { engine = "LocalStt", recognitionModel = SpeechModelIdsOf(CloudSpeechModels.GroqProviderId) });
        chosen.EnsureSuccessStatusCode();
        var status = await ReadAsync("/api/speech/status");

        status.GetProperty("ready").GetBoolean().ShouldBeTrue();
        status.GetProperty("reason").ValueKind.ShouldBe(JsonValueKind.Null);
        status.GetProperty("chosenModel").GetString().ShouldBe("NotNeeded");
        status.TryGetProperty("localRecognition", out _).ShouldBeFalse();
    }

    [Test]
    public async Task The_status_says_no_local_service_until_the_owner_switches_speech_off()
    {
        (await ReadAsync("/api/speech/status")).GetProperty("reason").GetString().ShouldBe("NoLocalService");

        (await _host.Client.PutAsJsonAsync("/api/speech/settings", new { engine = "None" })).EnsureSuccessStatusCode();

        (await ReadAsync("/api/speech/status")).GetProperty("reason").GetString().ShouldBe("NotConfigured");
    }

    [Test]
    public async Task The_voice_is_not_available()
    {
        var voice = await ReadAsync("/api/speech/voice");

        voice.GetProperty("ready").GetBoolean().ShouldBeFalse();
        voice.GetProperty("reason").GetString().ShouldBe("NoLocalService");
        voice.GetProperty("models").GetString().ShouldBe("NotNeeded");
    }

    [Test]
    public async Task A_synthesis_answers_409_no_local_service()
    {
        using var content = new StringContent("{\"text\":\"Hallo Welt.\",\"language\":\"de\"}", Encoding.UTF8, "application/json");
        var response = await _host.Client.PostAsync("/api/speech/synthesize", content);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("kind").GetString().ShouldBe("NoLocalService");
    }

    [Test]
    public async Task A_local_model_is_refused()
    {
        var response = await _host.Client.PutAsJsonAsync(
            "/api/speech/settings", new { engine = "LocalStt", recognitionModel = "parakeet-tdt-0.6b-v3-int8" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static string SpeechModelIdsOf(string providerId) => CloudSpeechModels.All.Single(model => model.ProviderId == providerId).Id;

    private async Task<JsonElement> ReadAsync(string path)
    {
        var response = await _host.Client.GetAsync(path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }
}
