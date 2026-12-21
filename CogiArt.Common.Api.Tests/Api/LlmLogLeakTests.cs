// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// No log line of the LLM routes holds a key, a protected key, the user info of a refused address or a provider's words: a provider is
/// created and changed with a key, an address with user info is refused, and the model update runs over the real model endpoint
/// client against a provider that answers with its own words in every body, with every category at Trace. The answers carry no key.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmLogLeakTests
{
    private const string ProvidersPath = "/api/llm/providers";
    private const string ProviderId = "leak";
    private const string ApiKey = "llm-leak-key-5e1d";
    private const string ChangedKey = "llm-leak-key-changed-77b2";
    private const string UserInfo = "leakuser:leakpass-3c";
    private const string ProviderWords = "LLMLEAKMARKER-91f0";
    private const string ModelsAnswer = """{"data":[{"id":"chat-model","name":"Chat LLMLEAKMARKER-91f0"}]}""";
    private const string ErrorAnswer = """{"error":{"message":"rejected LLMLEAKMARKER-91f0","type":"invalid_request_error"}}""";

    [Test]
    public async Task No_line_holds_the_key_the_protected_key_the_prompt_or_the_provider_text()
    {
        await TestDatabase.ResetAsync();
        await using var host = await TestHost.StartLlmAsync(overrides: services =>
            services.Configure<LoggerFilterOptions>(options => options.MinLevel = LogLevel.Trace));
        host.Llm.Respond = request => new HttpResponseMessage(
            request.RequestUri!.AbsolutePath.EndsWith("/models", StringComparison.Ordinal) ? HttpStatusCode.OK : HttpStatusCode.BadRequest)
        {
            Content = new StringContent(
                request.RequestUri.AbsolutePath.EndsWith("/models", StringComparison.Ordinal) ? ModelsAnswer : ErrorAnswer,
                Encoding.UTF8,
                MediaTypeNames.Application.Json),
        };

        var answers = new List<string>();
        var created = await host.Client.PostAsJsonAsync(ProvidersPath, new
        {
            providerId = ProviderId, providerName = "Leak", apiKey = ApiKey, requiresApiKey = true,
            baseUrl = "https://llm-leak.example/v1/", isEnabled = true, priority = 1,
        });
        created.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var refused = await host.Client.PostAsJsonAsync(ProvidersPath, new
        {
            providerId = "other", providerName = "Other", apiKey = ApiKey, requiresApiKey = true,
            baseUrl = $"https://{UserInfo}@llm-leak.example/v1/", isEnabled = true, priority = 2,
        });
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        answers.Add(await refused.Content.ReadAsStringAsync());
        (await host.Client.PutAsJsonAsync($"{ProvidersPath}/{ProviderId}", new { apiKey = ChangedKey, isEnabled = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var synced = await host.Client.PostAsync("/api/llm/models/sync", null);
        synced.StatusCode.ShouldBe(HttpStatusCode.OK);
        answers.Add(await synced.Content.ReadAsStringAsync());
        answers.Add(await host.Client.GetStringAsync(ProvidersPath));
        answers.Add(await host.Client.GetStringAsync("/api/llm/models/sync-log"));

        host.Llm.Requests.Count(request => request.Client == LlmHttpClientNames.Sync).ShouldBeGreaterThanOrEqualTo(2);
        string protectedKey;
        await using (var check = TestDatabase.CreateContext())
        {
            protectedKey = (await check.Set<LlmProviderSetting>().SingleAsync()).ProtectedApiKey!;
        }

        var forbidden = new[] { ApiKey, ChangedKey, protectedKey, UserInfo, ProviderWords, "Reply with ok" };
        var logText = string.Join("\n", host.Logs.AllText);
        foreach (var secret in forbidden)
        {
            logText.ShouldNotContain(secret, Case.Sensitive);
        }

        foreach (var secret in new[] { ApiKey, ChangedKey, protectedKey, UserInfo })
        {
            string.Join("\n", answers).ShouldNotContain(secret, Case.Sensitive);
        }
    }
}
