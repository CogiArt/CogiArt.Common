// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Tasks;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The created tables keep the rules of the model: one default model at most, a model needs its provider (deleting the provider
/// deletes its models and their task rows), and the sync log stores its test results as JSON with the error kind as a number.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmMigrationShapeTests
{
    private const string UniqueViolation = "23505";
    private const string ForeignKeyViolation = "23503";

    private static readonly DateTime Now = new(2026, 12, 17, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_second_default_model_is_refused_by_the_database()
    {
        await using var context = TestDatabase.CreateContext();
        context.Add(Provider("openai"));
        context.Add(Model("a", "openai", isDefault: true));
        context.Add(Model("b", "openai", isDefault: true));

        var error = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());

        error.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(UniqueViolation);
    }

    [Test]
    public async Task Two_models_that_are_not_default_are_allowed()
    {
        await using var context = TestDatabase.CreateContext();
        context.Add(Provider("openai"));
        context.Add(Model("a", "openai", isDefault: true));
        context.Add(Model("b", "openai", isDefault: false));
        context.Add(Model("c", "openai", isDefault: false));

        await context.SaveChangesAsync();

        (await context.Set<LlmModelSetting>().CountAsync()).ShouldBe(3);
    }

    [Test]
    public async Task A_model_of_an_unknown_provider_is_refused()
    {
        await using var context = TestDatabase.CreateContext();
        context.Add(Model("a", "nobody", isDefault: false));

        var error = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());

        error.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(ForeignKeyViolation);
    }

    [Test]
    public async Task Deleting_a_provider_deletes_its_models_and_their_task_rows()
    {
        var model = Model("a", "openai", isDefault: false);
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(Provider("openai"));
            context.Add(model);
            await context.SaveChangesAsync();
            context.Add(new LlmTaskModel { TaskKey = "writing", ModelSettingId = model.Id, UpdatedUtc = Now });
            await context.SaveChangesAsync();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<LlmProviderSetting>().Where(provider => provider.ProviderId == "openai").ExecuteDeleteAsync();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.Set<LlmModelSetting>().CountAsync()).ShouldBe(0);
        (await check.Set<LlmTaskModel>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_sync_log_stores_the_error_kind_as_a_number()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(new LlmModelSyncLog
            {
                ProviderId = "openai",
                ProviderName = "OpenAI",
                SyncedUtc = Now,
                ModelTestResults = [new LlmModelSyncTestResult { ApiModelId = "gpt", ModelName = "GPT", ErrorKind = ModelTestErrorKind.RateLimited, DurationMs = 12 }],
            });
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        var json = await check.Database.SqlQueryRaw<string>("SELECT model_test_results::text AS \"Value\" FROM llm_model_sync_log").SingleAsync();
        json.ShouldContain("\"ErrorKind\": 2");
        (await check.Set<LlmModelSyncLog>().SingleAsync()).ModelTestResults.ShouldHaveSingleItem().ErrorKind.ShouldBe(ModelTestErrorKind.RateLimited);
    }

    private static LlmProviderSetting Provider(string providerId) =>
        new() { ProviderId = providerId, ProviderName = providerId, RequiresApiKey = true, IsEnabled = true, Priority = 50 };

    private static LlmModelSetting Model(string modelId, string providerId, bool isDefault) =>
        new() { ModelId = modelId, ModelName = modelId, ApiModelId = modelId, ProviderId = providerId, IsEnabled = true, IsDefault = isDefault };
}