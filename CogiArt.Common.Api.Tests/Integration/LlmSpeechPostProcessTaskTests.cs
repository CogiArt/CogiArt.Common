// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.LlmSpeech;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The task <c>speech-postprocess</c> (owner decision O1, 2026-12-18): it never falls back to the default model, even when the app
/// declares it so, is listed with "fast model recommended", and its bridge resolves only the model chosen for it (none without a
/// choice, the default model never). The carry-over statement an app runs once in its own migration moves a stored
/// <c>speech-correction</c> choice to <c>speech-postprocess</c> without overwriting a choice already made there, and run again it
/// changes nothing (a later "no model" stays).
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmSpeechPostProcessTaskTests
{
    private const string Provider = "groq";
    private const string DefaultModel = "default";
    private const string PostModel = "post-model";
    private const string PostApiModel = "post-api";
    private const string OtherModel = "other-model";

    private readonly List<TestDbContext> _contexts = [];
    private ISecretProtector _protector = null!;
    private ServiceProvider _services = null!;
    private Guid _postModelId;
    private Guid _otherModelId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _protector = LlmFactoryBuilder.Protector();
        var services = new ServiceCollection().AddLlmTestServices();
        services.AddHttpClient(LlmHttpClientNames.Llm);
        _services = services.BuildServiceProvider();

        await using var context = TestDatabase.CreateContext();
        context.Set<LlmProviderSetting>().Add(new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = Provider, ProviderName = "Groq", BaseUrl = "https://api.groq.com/openai/v1/",
            ProtectedApiKey = _protector.Protect("key"), RequiresApiKey = true, IsEnabled = true, Priority = 1,
        });
        await context.SaveChangesAsync();
        var post = Model(PostModel, PostApiModel, isDefault: false);
        var other = Model(OtherModel, "other-api", isDefault: false);
        context.Set<LlmModelSetting>().AddRange(Model(DefaultModel, "default-api", isDefault: true), post, other);
        await context.SaveChangesAsync();
        _postModelId = post.Id;
        _otherModelId = other.Id;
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
    public void The_task_never_falls_back_even_when_the_app_declares_it_so()
    {
        Registry(new KcLlmTask(LlmTaskKeys.SpeechPostProcess, "p", FallbackToDefault: true))
            .FallsBackToDefault(LlmTaskKeys.SpeechPostProcess).ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_choice_nothing_answers_and_the_list_recommends_a_fast_model()
    {
        (await Factory().ResolveDefaultAsync(CancellationToken.None)).ShouldNotBeNull();

        (await Factory().ResolveForTaskAsync(LlmTaskKeys.SpeechPostProcess, CancellationToken.None)).ShouldBeNull();
        (await Resolver().ResolveAsync(CancellationToken.None)).ShouldBeNull();
        var task = (await Service().ListAsync(CancellationToken.None)).Single(row => row.TaskKey == LlmTaskKeys.SpeechPostProcess);
        task.EffectiveModelId.ShouldBeNull();
        task.FallbackToDefault.ShouldBeFalse();
        task.FastModelRecommended.ShouldBeTrue();
    }

    [Test]
    public async Task The_bridge_resolves_the_chosen_model()
    {
        (await Service().SetAsync(LlmTaskKeys.SpeechPostProcess, PostModel, CancellationToken.None)).ShouldBe(SetLlmTaskModelResult.Done);

        (await Resolver().ResolveAsync(CancellationToken.None)).ShouldNotBeNull().ModelId.ShouldBe(PostApiModel);
    }

    [Test]
    public async Task Without_the_task_declared_the_bridge_asks_nothing()
    {
        var factory = Substitute.For<ILlmProviderFactory>();

        (await new LlmTaskSpeechPostProcessModelResolver(factory, Registry(new KcLlmTask("writing", "w"))).ResolveAsync(CancellationToken.None))
            .ShouldBeNull();

        await factory.DidNotReceiveWithAnyArgs().ResolveForTaskAsync(default!, default);
        await factory.DidNotReceiveWithAnyArgs().ResolveDefaultAsync(default);
    }

    [Test]
    public async Task The_carry_over_moves_the_correction_choice_once_and_a_later_none_stays()
    {
        await StoreAsync(LlmTaskKeys.SpeechCorrection, _postModelId);

        await CarryOverAsync();

        (await RowsAsync()).ShouldBe([(LlmTaskKeys.SpeechPostProcess, _postModelId)]);
        (await Resolver().ResolveAsync(CancellationToken.None)).ShouldNotBeNull().ModelId.ShouldBe(PostApiModel);

        await Service().SetAsync(LlmTaskKeys.SpeechPostProcess, null, CancellationToken.None);
        await CarryOverAsync();

        (await RowsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_carry_over_never_overwrites_a_choice_already_made_for_post_processing()
    {
        await StoreAsync(LlmTaskKeys.SpeechCorrection, _postModelId);
        await StoreAsync(LlmTaskKeys.SpeechPostProcess, _otherModelId);

        await CarryOverAsync();

        (await RowsAsync()).ShouldBe(
            [(LlmTaskKeys.SpeechCorrection, _postModelId), (LlmTaskKeys.SpeechPostProcess, _otherModelId)], ignoreOrder: true);
    }

    private static LlmTaskRegistry Registry(params KcLlmTask[] tasks) =>
        new(Options.Create(new CogiArtCommonOptions { Llm = new KcLlmOptions { SecretPurpose = LlmFactoryBuilder.SecretPurpose, Tasks = tasks } }));

    private static LlmTaskRegistry DeclaredRegistry() =>
        Registry(new KcLlmTask("writing", "w"), new KcLlmTask(LlmTaskKeys.SpeechPostProcess, "p"));

    private LlmProviderFactory Factory()
    {
        var context = NewContext();
        return new LlmProviderFactory(
            _services,
            _services.GetRequiredService<IHttpClientFactory>(),
            new LlmSettingsRepository<TestDbContext>(context),
            new LlmTaskModelRepository<TestDbContext>(context),
            DeclaredRegistry(),
            LlmFactoryBuilder.Usability(_protector),
            NullLogger<LlmProviderFactory>.Instance,
            new NoLlmProviderRest());
    }

    private LlmTaskSpeechPostProcessModelResolver Resolver() => new(Factory(), DeclaredRegistry());

    private LlmTaskModelService Service()
    {
        var context = NewContext();
        return new LlmTaskModelService(
            new LlmSettingsRepository<TestDbContext>(context), new LlmTaskModelRepository<TestDbContext>(context), DeclaredRegistry(),
            LlmFactoryBuilder.Usability(_protector), TimeProvider.System, new NoLlmProviderRest());
    }

    private static async Task StoreAsync(string taskKey, Guid modelId)
    {
        await using var context = TestDatabase.CreateContext();
        context.Set<LlmTaskModel>().Add(new LlmTaskModel { TaskKey = taskKey, ModelSettingId = modelId, UpdatedUtc = DateTime.UtcNow });
        await context.SaveChangesAsync();
    }

    private static async Task CarryOverAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(LlmTaskModelCarryOver.SpeechCorrectionToPostProcessSql);
    }

    private static async Task<List<(string, Guid)>> RowsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Set<LlmTaskModel>().AsNoTracking().ToListAsync()).Select(row => (row.TaskKey, row.ModelSettingId)).ToList();
    }

    private static LlmModelSetting Model(string modelId, string apiModelId, bool isDefault) => new()
    {
        Id = Guid.NewGuid(), ModelId = modelId, ModelName = modelId, ApiModelId = apiModelId, ProviderId = Provider,
        IsEnabled = true, IsDefault = isDefault,
    };

    private TestDbContext NewContext()
    {
        var context = TestDatabase.CreateContext();
        _contexts.Add(context);
        return context;
    }
}
