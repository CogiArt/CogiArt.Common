// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// The lock on the AI provider settings (ported): while it is on, creating, changing, deleting and discovering providers answer 403
/// with the title <c>providerSettingsLocked</c>, every other route stays open (also the model update of one provider), and the UI
/// learns about the lock. An app's own refusal (here: a filter of its configure callback) comes before the lock.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmProviderLockApiTests
{
    private const string ProvidersPath = "/api/llm/providers";
    private const string AdministrationPath = "/api/llm/administration";
    private const string LockedTitle = "providerSettingsLocked";
    private const string LockedProperty = "providerSettingsLocked";

    private static readonly string[] LockedRoutes =
        ["POST api/llm/providers", "POST api/llm/providers/discover", "PUT api/llm/providers/{providerId}", "DELETE api/llm/providers/{providerId}"];

    private TestHost _locked = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _locked = await TestHost.StartLlmAsync(llm => llm.ProviderSettingsLocked = true);
        _client = _locked.Client;
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await _locked.DisposeAsync();

    [Test]
    public async Task Creating_changing_deleting_and_discovering_providers_is_refused_with_403()
    {
        await ShouldBeLockedAsync(await _client.PostAsJsonAsync(ProvidersPath, new
        {
            providerId = "groq", providerName = "Groq", apiKey = "k", requiresApiKey = true,
            baseUrl = "https://api.groq.com/openai/v1", isEnabled = true, priority = 7,
        }));
        await ShouldBeLockedAsync(await _client.PutAsJsonAsync($"{ProvidersPath}/openai", new { apiKey = "k", isEnabled = true }));
        await ShouldBeLockedAsync(await _client.DeleteAsync($"{ProvidersPath}/openai"));
        await ShouldBeLockedAsync(await _client.PostAsJsonAsync($"{ProvidersPath}/discover", new { webSearch = false }));
        await ShouldBeLockedAsync(await _client.PostAsync($"{ProvidersPath}/discover", null));
    }

    [Test]
    public async Task Locked_settings_refuse_the_four_provider_writes_and_allow_the_per_provider_sync()
    {
        foreach (var (route, method, _) in _locked.LlmKindsByRoute)
        {
            var path = "/" + route.Replace("{providerId}", "openai", StringComparison.Ordinal)
                .Replace("{modelId}", "openai-gpt", StringComparison.Ordinal)
                .Replace("{taskKey}", "writing", StringComparison.Ordinal);
            using var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = JsonContent.Create(new { }) };

            var response = await _client.SendAsync(request);

            var locked = LockedRoutes.Contains($"{method} {route}");
            var body = await response.Content.ReadAsStringAsync();
            (response.StatusCode == HttpStatusCode.Forbidden && body.Contains(LockedTitle, StringComparison.Ordinal))
                .ShouldBe(locked, $"{method} {route}");
        }
    }

    [Test]
    public async Task Reading_stays_allowed_and_the_ui_learns_about_the_lock()
    {
        (await _client.GetAsync(ProvidersPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await _client.GetStringAsync(AdministrationPath)).RootElement;
        body.GetProperty(LockedProperty).GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_request_the_app_refuses_gets_the_app_answer_before_the_lock()
    {
        await using var host = await TestHost.StartLlmAsync(
            llm => llm.ProviderSettingsLocked = true,
            endpoint: (builder, _) => builder.AddEndpointFilter((_, _) => ValueTask.FromResult<object?>(Results.Unauthorized())));

        (await host.Client.PostAsJsonAsync($"{ProvidersPath}/discover", new { webSearch = false })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await host.Client.DeleteAsync($"{ProvidersPath}/openai")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("/api/llm/providers/openai/models/sync")]
    [TestCase("/api/llm/models/sync")]
    public async Task The_model_update_is_not_refused_by_the_lock(string path)
    {
        var response = await _client.PostAsync(path, null);

        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(LockedTitle);
    }

    [Test]
    public async Task Without_the_setting_nothing_is_locked()
    {
        await using var host = await TestHost.StartLlmAsync();

        var body = JsonDocument.Parse(await host.Client.GetStringAsync(AdministrationPath)).RootElement;

        body.GetProperty(LockedProperty).GetBoolean().ShouldBeFalse();
    }

    private static async Task ShouldBeLockedAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).ShouldContain(LockedTitle);
    }
}
