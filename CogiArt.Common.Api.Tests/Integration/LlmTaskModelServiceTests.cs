// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The model per task: without a choice every task resolves like the default model; a usable choice answers its task only; a choice
/// that stops being usable stays stored while the default answers; only declared tasks are listed, resolved or set.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmTaskModelServiceTests
{
    private const string WritingTask = LlmFactoryBuilder.WritingTask;
    private const string DefaultProvider = "default-provider";
    private const string TaskProvider = "task-provider";
    private const string DefaultModel = "default";
    private const string TaskModel = "task-model";
    private const string DefaultApiModel = "default-api";
    private const string TaskApiModel = "task-api";
    private const string DefaultBaseUrl = "https://llm.test/v1/";
    private const string TaskBaseUrl = "https://task.test/v1/";
    private const string ApiKey = "test-key";

    private static readonly DateTime Now = new(2026, 12, 17, 9, 30, 0, DateTimeKind.Utc);

    private readonly List<TestDbContext> _contexts = [];
    private ISecretProtector _protector = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _protector = LlmFactoryBuilder.Protector();
        var services = new ServiceCollection().AddLlmTestServices();
        services.AddHttpClient(LlmHttpClientNames.Llm);
        _services = services.BuildServiceProvider();

        await using var context = TestDatabase.CreateContext();
        context.Set<LlmProviderSetting>().AddRange(Provider(DefaultProvider, DefaultBaseUrl), Provider(TaskProvider, TaskBaseUrl));
        await context.SaveChangesAsync();
        context.Set<LlmModelSetting>().AddRange(
            Model(DefaultModel, DefaultApiModel, DefaultProvider, isDefault: true), Model(TaskModel, TaskApiModel, TaskProvider));
        await context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        foreach (var context in _contexts)
        {
            await context.DisposeAsync();
        }

        _contexts.Clear();
        await _services.DisposeAsync();
    }

    [Test]
    public async Task Without_rows_writing_resolves_like_the_default_and_speech_correction_to_no_model()
    {
        var factory = Factory();
        var expected = await factory.ResolveDefaultAsync(CancellationToken.None);

        var llm = await Factory().ResolveForTaskAsync(WritingTask, CancellationToken.None);

        llm.ShouldNotBeNull();
        llm.ApiModelId.ShouldBe(expected!.ApiModelId);
        llm.Provider.GetType().ShouldBe(expected.Provider.GetType());
        llm.LocalCandidateBaseUrl.ShouldBe(expected.LocalCandidateBaseUrl);
        (await Factory().ResolveForTaskAsync(LlmTaskKeys.SpeechCorrection, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_usable_model_chosen_for_speech_correction_is_resolved()
    {
        (await Service().SetAsync(LlmTaskKeys.SpeechCorrection, TaskModel, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);

        (await Factory().ResolveForTaskAsync(LlmTaskKeys.SpeechCorrection, CancellationToken.None)).ShouldNotBeNull().ApiModelId.ShouldBe(TaskApiModel);
    }

    [TestCase("model off")]
    [TestCase("provider off")]
    [TestCase("key missing")]
    [TestCase("key undecryptable")]
    [TestCase("model deleted")]
    public async Task A_speech_correction_model_that_is_not_usable_gives_no_model_never_the_default(string breakage)
    {
        (await Service().SetAsync(LlmTaskKeys.SpeechCorrection, TaskModel, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);
        await using (var context = TestDatabase.CreateContext())
        {
            var provider = await context.Set<LlmProviderSetting>().SingleAsync(row => row.ProviderId == TaskProvider);
            var model = await context.Set<LlmModelSetting>().SingleAsync(row => row.ModelId == TaskModel);
            switch (breakage)
            {
                case "model off": model.IsEnabled = false; break;
                case "provider off": provider.IsEnabled = false; break;
                case "key missing": provider.ProtectedApiKey = null; break;
                case "model deleted": context.Remove(model); break;
                default: provider.ProtectedApiKey = "not-a-protected-payload"; break;
            }

            await context.SaveChangesAsync();
        }

        (await Factory().ResolveForTaskAsync(LlmTaskKeys.SpeechCorrection, CancellationToken.None)).ShouldBeNull();
        (await Factory().ResolveDefaultAsync(CancellationToken.None)).ShouldNotBeNull();
        var list = await Service().ListAsync(CancellationToken.None);
        list[1].EffectiveModelId.ShouldBeNull();
        list[1].FallbackToDefault.ShouldBeFalse();
    }

    [Test]
    public void Speech_correction_never_falls_back_even_when_the_app_declares_it_so()
    {
        var registry = new LlmTaskRegistry(Options.Create(new CogiArtCommonOptions
        {
            Llm = new KcLlmOptions
            {
                Tasks = [new KcLlmTask(WritingTask, "w"), new KcLlmTask(LlmTaskKeys.SpeechCorrection, "s", FallbackToDefault: true), new KcLlmTask("summary", "x", FallbackToDefault: false)],
            },
        }));

        registry.FallsBackToDefault(WritingTask).ShouldBeTrue();
        registry.FallsBackToDefault(LlmTaskKeys.SpeechCorrection).ShouldBeFalse();
        registry.FallsBackToDefault("summary").ShouldBeFalse();
    }

    [Test]
    public async Task A_usable_task_model_is_resolved_for_its_task_only()
    {
        (await Service().SetAsync(WritingTask, TaskModel, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);

        (await Factory().ResolveForTaskAsync(WritingTask, CancellationToken.None))!.ApiModelId.ShouldBe(TaskApiModel);
        (await Factory().ResolveForTaskAsync(LlmTaskKeys.SpeechCorrection, CancellationToken.None)).ShouldBeNull();
    }

    [TestCase("model off")]
    [TestCase("provider off")]
    [TestCase("key missing")]
    [TestCase("key undecryptable")]
    public async Task A_task_model_that_is_not_usable_falls_back_to_the_default(string breakage)
    {
        (await Service().SetAsync(WritingTask, TaskModel, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);
        await using (var context = TestDatabase.CreateContext())
        {
            var provider = await context.Set<LlmProviderSetting>().SingleAsync(row => row.ProviderId == TaskProvider);
            var model = await context.Set<LlmModelSetting>().SingleAsync(row => row.ModelId == TaskModel);
            switch (breakage)
            {
                case "model off": model.IsEnabled = false; break;
                case "provider off": provider.IsEnabled = false; break;
                case "key missing": provider.ProtectedApiKey = null; break;
                default: provider.ProtectedApiKey = "not-a-protected-payload"; break;
            }

            await context.SaveChangesAsync();
        }

        var llm = await Factory().ResolveForTaskAsync(WritingTask, CancellationToken.None);

        llm.ShouldNotBeNull().ApiModelId.ShouldBe(DefaultApiModel);
        (await Repository().ListAsync(CancellationToken.None)).ShouldHaveSingleItem().TaskKey.ShouldBe(WritingTask);
    }

    [Test]
    public async Task A_keyless_local_task_model_is_usable()
    {
        const string LocalUrl = "http://192.168.1.20:11434/v1/";
        await using (var context = TestDatabase.CreateContext())
        {
            context.Set<LlmProviderSetting>().Add(new LlmProviderSetting
            {
                Id = Guid.NewGuid(), ProviderId = LlmProviderIds.Ollama, ProviderName = "Ollama", BaseUrl = LocalUrl,
                RequiresApiKey = false, IsEnabled = true, Priority = 1,
            });
            await context.SaveChangesAsync();
            context.Set<LlmModelSetting>().Add(Model("llama", "llama3", LlmProviderIds.Ollama));
            await context.SaveChangesAsync();
        }

        (await Service().SetAsync(WritingTask, "llama", CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);
        var llm = await Factory().ResolveForTaskAsync(WritingTask, CancellationToken.None);

        llm.ShouldNotBeNull().ApiModelId.ShouldBe("llama3");
        llm.LocalCandidateBaseUrl.ShouldBe(LocalUrl);
    }

    [Test]
    public async Task Resolving_an_undeclared_task_throws()
    {
        var error = await Should.ThrowAsync<ArgumentException>(() => Factory().ResolveForTaskAsync("translation", CancellationToken.None));

        error.Message.ShouldStartWith(LlmProviderFactory.UndeclaredTaskMessage);
    }

    [Test]
    public async Task A_row_of_an_undeclared_key_is_not_listed_and_not_deleted()
    {
        var modelId = await ModelGuidAsync(TaskModel);
        await Repository().UpsertAsync("retired-task", modelId, Now, CancellationToken.None);

        var list = await Service().ListAsync(CancellationToken.None);
        (await Service().SetAsync(WritingTask, null, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);
        (await Service().SetAsync("retired-task", null, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.UnknownTask);

        list.Select(task => task.TaskKey).ShouldBe([WritingTask, LlmTaskKeys.SpeechCorrection]);
        (await Repository().ListAsync(CancellationToken.None)).ShouldHaveSingleItem().TaskKey.ShouldBe("retired-task");
    }

    [Test]
    public async Task Setting_null_deletes_the_row()
    {
        await Service().SetAsync(WritingTask, TaskModel, CancellationToken.None);

        (await Service().SetAsync(WritingTask, null, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);

        (await Repository().ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task Setting_a_model_stores_its_id_and_the_time()
    {
        (await Service().SetAsync(WritingTask, TaskModel, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);
        (await Service().SetAsync(WritingTask, DefaultModel, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);

        var row = (await Repository().ListAsync(CancellationToken.None)).ShouldHaveSingleItem();
        row.ModelSettingId.ShouldBe(await ModelGuidAsync(DefaultModel));
        row.UpdatedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task Setting_an_unusable_model_is_refused_and_writes_nothing()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.Set<LlmModelSetting>().SingleAsync(row => row.ModelId == TaskModel)).IsEnabled = false;
            await context.SaveChangesAsync();
        }

        (await Service().SetAsync(WritingTask, TaskModel, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.ModelNotUsable);
        (await Service().SetAsync(WritingTask, "no-such-model", CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.UnknownModel);
        (await Service().SetAsync("translation", DefaultModel, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.UnknownTask);

        (await Repository().ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task Deleting_the_model_cascades_the_row()
    {
        await Service().SetAsync(WritingTask, TaskModel, CancellationToken.None);

        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<LlmModelSetting>().Where(row => row.ModelId == TaskModel).ExecuteDeleteAsync();
        }

        (await Repository().ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task Deleting_the_provider_cascades_the_row()
    {
        await Service().SetAsync(WritingTask, TaskModel, CancellationToken.None);

        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<LlmProviderSetting>().Where(row => row.ProviderId == TaskProvider).ExecuteDeleteAsync();
        }

        (await Repository().ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task List_shows_the_stored_model_and_the_effective_default_when_the_stored_one_is_off()
    {
        await Service().SetAsync(WritingTask, TaskModel, CancellationToken.None);
        var before = await Service().ListAsync(CancellationToken.None);
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.Set<LlmProviderSetting>().SingleAsync(row => row.ProviderId == TaskProvider)).IsEnabled = false;
            await context.SaveChangesAsync();
        }

        var after = await Service().ListAsync(CancellationToken.None);

        before[0].ShouldBe(new LlmTaskSummary(WritingTask, "llm.task.writing", TaskModel, TaskModel, "Task model", false, true));
        after[0].ShouldBe(new LlmTaskSummary(WritingTask, "llm.task.writing", TaskModel, DefaultModel, "Default model", false, true));
        after[1].ShouldBe(new LlmTaskSummary(LlmTaskKeys.SpeechCorrection, "llm.task.speech-correction", null, null, null, true, false));
    }

    [Test]
    public async Task A_model_deleted_between_the_check_and_the_write_is_refused_like_an_unusable_one()
    {
        var vanished = Model("vanished", "vanished-api", TaskProvider);
        var settings = Substitute.For<ILlmSettingsRepository>();
        settings.FindModelAsync("vanished", Arg.Any<CancellationToken>()).Returns(vanished);
        settings.FindProviderAsync(TaskProvider, Arg.Any<CancellationToken>()).Returns(Provider(TaskProvider, TaskBaseUrl));

        var result = await Service(settings).SetAsync(WritingTask, "vanished", CancellationToken.None);

        result.ShouldBe(SetLlmTaskModelResult.ModelNotUsable);
        (await Repository().ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task List_shows_the_default_as_effective_and_names_the_provider_whose_stored_key_of_the_task_model_no_longer_opens()
    {
        await Service().SetAsync(WritingTask, TaskModel, CancellationToken.None);
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.Set<LlmProviderSetting>().SingleAsync(row => row.ProviderId == TaskProvider)).ProtectedApiKey = "not-a-protected-payload";
            await context.SaveChangesAsync();
        }

        var list = await Service().ListAsync(CancellationToken.None);
        var resolved = await Factory().ResolveForTaskAsync(WritingTask, CancellationToken.None);

        list[0].ShouldBe(new LlmTaskSummary(WritingTask, "llm.task.writing", TaskModel, DefaultModel, "Default model", false, true, TaskProvider));
        resolved.ShouldNotBeNull().ApiModelId.ShouldBe(DefaultApiModel);
    }

    [Test]
    public async Task List_shows_no_effective_model_and_names_the_provider_when_the_key_of_the_default_no_longer_opens()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.Set<LlmProviderSetting>().SingleAsync(row => row.ProviderId == DefaultProvider)).ProtectedApiKey = "not-a-protected-payload";
            await context.SaveChangesAsync();
        }

        var list = await Service().ListAsync(CancellationToken.None);

        list[0].ShouldBe(new LlmTaskSummary(WritingTask, "llm.task.writing", null, null, null, false, true, DefaultProvider));
        list[1].ShouldBe(new LlmTaskSummary(LlmTaskKeys.SpeechCorrection, "llm.task.speech-correction", null, null, null, true, false));
        (await Factory().ResolveForTaskAsync(WritingTask, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_speech_correction_model_whose_key_no_longer_opens_gives_no_model_and_names_its_provider()
    {
        (await Service().SetAsync(LlmTaskKeys.SpeechCorrection, TaskModel, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);
        await using (var context = TestDatabase.CreateContext())
        {
            (await context.Set<LlmProviderSetting>().SingleAsync(row => row.ProviderId == TaskProvider)).ProtectedApiKey = "not-a-protected-payload";
            await context.SaveChangesAsync();
        }

        var list = await Service().ListAsync(CancellationToken.None);

        list[1].ShouldBe(new LlmTaskSummary(
            LlmTaskKeys.SpeechCorrection, "llm.task.speech-correction", TaskModel, null, null, true, false, TaskProvider));
        list[0].KeyUnreadableProviderId.ShouldBeNull();
    }

    [Test]
    public async Task A_switched_off_provider_with_an_unreadable_key_is_not_named_as_the_reason()
    {
        await Service().SetAsync(WritingTask, TaskModel, CancellationToken.None);
        await using (var context = TestDatabase.CreateContext())
        {
            var provider = await context.Set<LlmProviderSetting>().SingleAsync(row => row.ProviderId == TaskProvider);
            provider.ProtectedApiKey = "not-a-protected-payload";
            provider.IsEnabled = false;
            await context.SaveChangesAsync();
        }

        (await Service().ListAsync(CancellationToken.None))[0].KeyUnreadableProviderId.ShouldBeNull();
    }

    private LlmProviderFactory Factory() =>
        LlmFactoryBuilder.Factory(_services, NewContext(), _protector, NullLogger<LlmProviderFactory>.Instance);

    private LlmTaskModelService Service(ILlmSettingsRepository? settings = null)
    {
        var context = NewContext();
        var options = Options.Create(LlmFactoryBuilder.Options());
        return new LlmTaskModelService(
            settings ?? new LlmSettingsRepository<TestDbContext>(context), new LlmTaskModelRepository<TestDbContext>(context),
            new LlmTaskRegistry(options), LlmFactoryBuilder.Usability(_protector), new FixedTimeProvider(Now), new NoLlmProviderRest());
    }

    private LlmTaskModelRepository<TestDbContext> Repository() => new(NewContext());

    private TestDbContext NewContext()
    {
        var context = TestDatabase.CreateContext();
        _contexts.Add(context);
        return context;
    }

    private async Task<Guid> ModelGuidAsync(string modelId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<LlmModelSetting>().Where(row => row.ModelId == modelId).Select(row => row.Id).SingleAsync();
    }

    private LlmProviderSetting Provider(string providerId, string baseUrl) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = baseUrl,
        ProtectedApiKey = _protector.Protect(ApiKey), RequiresApiKey = true, IsEnabled = true, Priority = 1,
    };

    private static LlmModelSetting Model(string modelId, string apiModelId, string providerId, bool isDefault = false) => new()
    {
        Id = Guid.NewGuid(), ModelId = modelId, ModelName = modelId == DefaultModel ? "Default model" : modelId == TaskModel ? "Task model" : modelId,
        ApiModelId = apiModelId, ProviderId = providerId, IsEnabled = true, IsDefault = isDefault,
    };

    private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utcNow);
    }
}