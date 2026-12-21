// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// The model per task through the API: the declared tasks in their order with the stored and the effective model, and the owner's
/// choice of a model (or the default) for one task.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmTaskEndpointTests
{
    private const string TasksPath = "/api/llm/tasks";
    private const string ProviderId = "groq";
    private const string DefaultModel = "groq-default";
    private const string OtherModel = "groq-other";
    private const string WritingTask = "writing";

    private TestHost _host = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _host = await TestHost.StartLlmAsync(llm => llm.Tasks =
        [
            new KcLlmTask(WritingTask, "llm.task.writing"),
            new KcLlmTask(LlmTaskKeys.SpeechCorrection, "llm.task.speech-correction"),
        ]);
        _client = _host.Client;
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await _host.DisposeAsync();

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        (await _client.PostAsJsonAsync("/api/llm/providers", new
        {
            providerId = ProviderId, providerName = "Groq", apiKey = "gsk-task-api-test-key", requiresApiKey = true,
            baseUrl = "https://api.groq.com/openai/v1/", isEnabled = true, priority = 1,
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        foreach (var modelId in new[] { DefaultModel, OtherModel })
        {
            (await _client.PostAsJsonAsync("/api/llm/models", new { modelId, modelName = modelId, apiModelId = modelId, providerId = ProviderId }))
                .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await _client.PutAsync($"/api/llm/models/{DefaultModel}/default", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task The_list_names_the_declared_tasks_in_order_and_recommends_a_fast_model_only_for_the_speech_correction()
    {
        var tasks = await ListAsync();

        tasks.Select(task => task.GetProperty("taskKey").GetString()).ShouldBe([WritingTask, LlmTaskKeys.SpeechCorrection]);
        tasks.Select(task => task.GetProperty("fastModelRecommended").GetBoolean()).ShouldBe([false, true]);
        tasks[0].EnumerateObject().Select(property => property.Name).ShouldBe(
            ["taskKey", "labelKey", "modelId", "effectiveModelId", "effectiveModelName", "fastModelRecommended", "fallbackToDefault", "keyUnreadableProviderId"], ignoreOrder: true);
        tasks.ShouldAllBe(task => task.GetProperty("modelId").ValueKind == JsonValueKind.Null);
        tasks.Select(task => task.GetProperty("fallbackToDefault").GetBoolean()).ShouldBe([true, false]);
        tasks[0].GetProperty("effectiveModelId").GetString().ShouldBe(DefaultModel);
        tasks[1].GetProperty("effectiveModelId").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_task_pointed_at_a_model_lists_it_and_null_gives_the_default_back_and_removes_the_row()
    {
        (await PutAsync(WritingTask, OtherModel)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var chosen = (await ListAsync())[0];
        (chosen.GetProperty("modelId").GetString(), chosen.GetProperty("effectiveModelId").GetString()).ShouldBe((OtherModel, OtherModel));

        (await PutAsync(WritingTask, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ListAsync())[0].GetProperty("modelId").ValueKind.ShouldBe(JsonValueKind.Null);
        await using var check = TestDatabase.CreateContext();
        (await check.Set<LlmTaskModel>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task An_unknown_task_is_not_found()
    {
        (await PutAsync("translation", OtherModel)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task An_unknown_model_is_not_found()
    {
        (await PutAsync(WritingTask, "groq-missing")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_disabled_model_is_a_conflict_and_stores_nothing()
    {
        (await _client.PutAsJsonAsync($"/api/llm/models/{OtherModel}/enabled", new { isEnabled = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await PutAsync(WritingTask, OtherModel)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        await using var check = TestDatabase.CreateContext();
        (await check.Set<LlmTaskModel>().CountAsync()).ShouldBe(0);
    }

    [TestCase("a/b")]
    [TestCase("..")]
    public async Task A_model_id_that_is_not_addressable_is_refused_with_its_key(string modelId)
    {
        var response = await PutAsync(WritingTask, modelId);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors")
            .EnumerateObject().Select(property => property.Name).ShouldBe(["ModelId"]);
    }

    [Test]
    public async Task A_body_over_one_kilobyte_is_refused_with_413()
    {
        var response = await PutAsync(WritingTask, new string('m', LlmFieldLimits.MaxTaskBodyBytes));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Test]
    public async Task A_body_that_is_not_json_is_refused()
    {
        var response = await _client.PutAsync(
            $"{TasksPath}/{WritingTask}", new StringContent("{", Encoding.UTF8, MediaTypeNames.Application.Json));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private Task<HttpResponseMessage> PutAsync(string taskKey, string? modelId) =>
        _client.PutAsJsonAsync($"{TasksPath}/{taskKey}", new { modelId });

    private async Task<List<JsonElement>> ListAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync(TasksPath)).RootElement.EnumerateArray().ToList();
}
