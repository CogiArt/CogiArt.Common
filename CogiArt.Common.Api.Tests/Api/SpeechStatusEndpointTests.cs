// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// The speech status: not configured with speech switched off; otherwise (the local engine stored, or by default with nothing stored)
/// the answer of the health route of the configured service (success is ready, an error status is refused, no answer is unreachable;
/// a reachable service is also asked for its list of models);
/// the health request carries no key and no browser header; the words of the service never come back.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechStatusEndpointTests
{
    private const string StatusPath = "/api/speech/status";
    private const string SettingsPath = "/api/speech/settings";
    private const string ServiceAddress = "https://stt.example.org:8443/base/";
    private const string EngineWords = "engine-words-never-shown-5c0d";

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
        _host.Logs.Clear();
        _service.Clear();
        _answer = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }

    [Test]
    public async Task Nothing_stored_asks_the_configured_service_with_the_local_engine()
    {
        var status = await GetAsync();

        AssertStatus(status, "LocalStt", true, null);
        HealthRequests().Single().Uri.ShouldBe(new Uri(ServiceAddress + "health"));
    }

    [Test]
    public async Task With_the_engine_off_it_is_not_configured_and_the_service_is_not_asked()
    {
        await ConfigureAsync("None");

        AssertStatus(await GetAsync(), "None", false, "NotConfigured");
        _service.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_service_that_answers_the_health_check_is_ready_with_a_null_reason()
    {
        await ConfigureAsync("LocalStt");

        var status = await GetAsync();

        AssertStatus(status, "LocalStt", true, null);
        var request = HealthRequests().Single();
        request.Method.ShouldBe(HttpMethod.Get);
        request.Uri.ShouldBe(new Uri(ServiceAddress + "health"));
        request.Authorization.ShouldBeNull();
        foreach (var name in new[] { "Origin", "Cookie", "Referer", "Authorization" })
        {
            request.HeaderNames.ShouldNotContain(name, StringComparer.OrdinalIgnoreCase);
        }
    }

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.InternalServerError)]
    public async Task A_service_that_answers_an_error_is_not_ready_refused_and_its_words_never_come_back(HttpStatusCode code)
    {
        await ConfigureAsync("LocalStt");
        _answer = _ => Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(EngineWords) });

        var response = await _client.GetAsync(StatusPath);

        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(EngineWords);
        AssertStatus(JsonDocument.Parse(text).RootElement, "LocalStt", false, "Refused");
        string.Join("\n", _host.Logs.AllText).ShouldNotContain(EngineWords);
    }

    [Test]
    public async Task A_service_that_does_not_answer_is_not_ready_unreachable()
    {
        await ConfigureAsync("LocalStt");
        _answer = _ => throw new HttpRequestException(EngineWords);

        var response = await _client.GetAsync(StatusPath);

        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(EngineWords);
        AssertStatus(JsonDocument.Parse(text).RootElement, "LocalStt", false, "Unreachable");
    }

    private async Task ConfigureAsync(string engine) =>
        (await _client.PutAsJsonAsync(SettingsPath, new { engine })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

    private List<CapturedSttRequest> HealthRequests() =>
        _service.Requests.Where(request => request.Uri.AbsolutePath.EndsWith("/health", StringComparison.Ordinal)).ToList();

    private async Task<JsonElement> GetAsync()
    {
        var response = await _client.GetAsync(StatusPath);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static void AssertStatus(JsonElement status, string engine, bool ready, string? reason)
    {
        string[] local = engine == "LocalStt" ? ["localRecognition"] : [];
        status.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["engine", "ready", "reason", "chosenModel", "pauseMs", .. local], ignoreOrder: true);
        status.GetProperty("engine").GetString().ShouldBe(engine);
        status.GetProperty("ready").GetBoolean().ShouldBe(ready);
        status.GetProperty("reason").ValueKind.ShouldBe(reason is null ? JsonValueKind.Null : JsonValueKind.String);
        if (reason is not null)
        {
            status.GetProperty("reason").GetString().ShouldBe(reason);
        }
    }
}
