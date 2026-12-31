// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// An app that counts: the calls the library makes itself (speech correction, the tested model of the update) each count once, although
/// they are also reported to the app's usage meter, and today's count is read through the API.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmDailyUsageApiTests
{
    private const string UsagePath = "/api/llm/usage/today";
    private const string ModelList = """{"data":[{"id":"llama"}]}""";
    private const string Completion =
        """{"choices":[{"index":0,"message":{"role":"assistant","content":"Guten Morgen."},"finish_reason":"stop"}],"usage":{"prompt_tokens":7,"completion_tokens":2,"total_tokens":9}}""";

    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private RecordingUsageMeter _meter = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _meter = new RecordingUsageMeter();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<CountingTestDbContext>(options =>
            options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        builder.Services.AddSingleton<ILlmUsageMeter>(_meter);
        builder.Services.AddCogiArtCommon<CountingTestDbContext>(options =>
        {
            options.Speech.LocalSttUrl = TestHost.TestSpeechServiceUrl;
            options.Llm.Enabled = true;
            options.Llm.CountDailyUsage = true;
            options.Llm.SecretPurpose = TestHost.TestSecretPurpose;
            options.Llm.Tasks = [new KcLlmTask(LlmTaskKeys.SpeechCorrection, "llm.task.speech-correction")];
        });
        builder.Services.AddProblemDetails();
        builder.Services.RemoveAll<ILlmHttpClientCustomizer>();
        builder.Services.AddSingleton<ILlmHttpClientCustomizer, ScriptedLlmHttpClientCustomizer>();
        builder.Services.WithoutModelInstaller();
        _app = builder.Build();
        _app.MapCogiArtCommonLlm((_, _) => { });
        ((ScriptedLlmHttpClientCustomizer)_app.Services.GetRequiredService<ILlmHttpClientCustomizer>()).Respond = request =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    request.Method == HttpMethod.Get ? ModelList : Completion, Encoding.UTF8, MediaTypeNames.Application.Json),
            };
        await _app.StartAsync();
        _client = _app.GetTestClient();
        (await _client.PostAsJsonAsync("/api/llm/providers", new
        {
            providerId = "groq", providerName = "Groq", apiKey = "test-key", requiresApiKey = true,
            baseUrl = "https://api.groq.com/openai/v1/", isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Test]
    public async Task A_day_without_a_call_reads_as_zero()
    {
        var today = await TodayAsync();

        (today.GetProperty("counted").GetBoolean(), today.GetProperty("calls").GetInt64()).ShouldBe((true, 0L));
    }

    [Test]
    public async Task The_tested_model_of_the_update_counts_once()
    {
        (await _client.PostAsync("/api/llm/models/sync", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var today = await TodayAsync();
        _meter.Added.Count.ShouldBe(1);
        (today.GetProperty("calls").GetInt64(), today.GetProperty("inputTokens").GetInt64(), today.GetProperty("outputTokens").GetInt64())
            .ShouldBe((1L, 7L, 2L));
    }

    [Test]
    public async Task A_speech_correction_counts_once()
    {
        (await _client.PostAsync("/api/llm/models/sync", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.PutAsJsonAsync("/api/llm/tasks/speech-correction", new { modelId = "groq-llama" })).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);
        var before = (await TodayAsync()).GetProperty("calls").GetInt64();
        _meter.Added.Clear();

        await using var scope = _app.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISpeechAiCorrector>()
            .CorrectAsync("guten morgen", "de", [], TimeSpan.FromSeconds(30), null, CancellationToken.None);

        result.Outcome.ShouldNotBe(SpeechStepOutcome.Skipped);
        _meter.Added.Count.ShouldBe(1);
        ((await TodayAsync()).GetProperty("calls").GetInt64() - before).ShouldBe(1);
    }

    private async Task<JsonElement> TodayAsync() => JsonDocument.Parse(await _client.GetStringAsync(UsagePath)).RootElement;
}
