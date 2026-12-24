// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.LlmSpeech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Speech;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>A resting provider through the real factory, cloud speech source, status and task list, not through the empty rule.</summary>
[TestFixture]
[NonParallelizable]
public class AppLinkProviderRestChainTests
{
    private const string Task_ = "rest-test-task";
    private const string RestingModel = "resting-model";

    private readonly LlmProviderRest _rest = new(new FakeSharedSectionStore(new FakeSharedContent()));
    private DataProtectionSecretProtector _protector = null!;
    private ServiceProvider _services = null!;
    private TestDbContext _context = null!;
    private LlmProviderSetting _resting = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _protector = LlmFactoryBuilder.Protector();
        var services = new ServiceCollection().AddLlmTestServices();
        services.AddHttpClient(LlmHttpClientNames.Llm);
        services.AddHttpClient(LlmHttpClientNames.CloudStt);
        _services = services.BuildServiceProvider();
        _context = TestDatabase.CreateContext();
        _resting = Provider(CloudSpeechModels.GroqProviderId);
        var other = Provider(LlmProviderIds.DeepSeek);
        _context.Set<LlmProviderSetting>().AddRange(_resting, other);
        var chosen = Model(_resting.ProviderId, RestingModel, isDefault: false);
        _context.Set<LlmModelSetting>().AddRange(chosen, Model(other.ProviderId, "default-model", isDefault: true));
        _context.Set<LlmTaskModel>().Add(new LlmTaskModel { TaskKey = Task_, ModelSettingId = chosen.Id, UpdatedUtc = DateTime.UtcNow });
        await _context.SaveChangesAsync();
        await _rest.RecordAsync(new Dictionary<string, string?>(), [_resting], CancellationToken.None);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _context.DisposeAsync();
        await _services.DisposeAsync();
    }

    [Test]
    public async Task The_default_does_not_stand_in_for_the_resting_model_of_a_task()
    {
        (await Factory().ResolveDefaultAsync(CancellationToken.None)).ShouldNotBeNull();

        (await Factory().ResolveForTaskAsync(Task_, CancellationToken.None)).ShouldBeNull();
        var task = (await Tasks().ListAsync(CancellationToken.None)).Single(row => row.TaskKey == Task_);
        task.EffectiveModelId.ShouldBeNull();
    }

    [Test]
    public async Task Cloud_speech_leaves_the_resting_provider_out()
    {
        var source = Source();

        (await source.ListUsableProviderIdsAsync(CancellationToken.None)).ShouldNotContain(_resting.ProviderId);
        (await source.CreateClientAsync(_resting.ProviderId, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_speech_status_says_that_the_provider_rests()
    {
        var target = TestSpeechTarget.Create();
        var models = new SpeechModelInstallStatus();
        var repository = new FakeSpeechSettingsRepository
        {
            Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, RecognitionModel = SpeechModelIds.CloudGroq },
        };
        var inventory = new SpeechModelInventory(
            Substitute.For<ILocalSpeechModelsClient>(), target, models, new SpeechModelInstallTrigger(), TimeProvider.System);
        var status = new SpeechStatusService(
            repository, target, Substitute.For<ILocalSttClient>(), new CloudSpeechProviders(Source()), models, inventory,
            new SharedSpeechReader(new NoAppLinkSharedContent(), target));

        (await status.GetAsync(CancellationToken.None)).Reason.ShouldBe(SpeechFailureKind.ProviderResting);
    }

    [Test]
    public async Task The_model_list_and_the_test_call_say_that_the_provider_rests()
    {
        var client = new ModelEndpointLlmProviderClient(
            _services.GetRequiredService<IHttpClientFactory>(), Factory(), new NoLlmHttpClientCustomizer(),
            NullLogger<ModelEndpointLlmProviderClient>.Instance);

        (await client.ListModelsAsync(_resting, CancellationToken.None)).Outcome.ShouldBe(ModelListOutcome.ProviderResting);
        (await client.TestModelAsync(_resting, "any", CancellationToken.None)).ErrorKind.ShouldBe(ModelTestErrorKind.ProviderResting);
    }

    private LlmTaskRegistry Registry()
    {
        var options = LlmFactoryBuilder.Options();
        options.Llm.Tasks = [new KcLlmTask(Task_, "label", FallbackToDefault: true)];
        return new LlmTaskRegistry(Options.Create(options));
    }

    private LlmProviderFactory Factory() =>
        new(_services, _services.GetRequiredService<IHttpClientFactory>(), new LlmSettingsRepository<TestDbContext>(_context),
            new LlmTaskModelRepository<TestDbContext>(_context), Registry(), LlmFactoryBuilder.Usability(_protector),
            NullLogger<LlmProviderFactory>.Instance, _rest);

    private LlmTaskModelService Tasks() =>
        new(new LlmSettingsRepository<TestDbContext>(_context), new LlmTaskModelRepository<TestDbContext>(_context), Registry(),
            LlmFactoryBuilder.Usability(_protector), TimeProvider.System, _rest);

    private StoredKeyCloudSpeechProviderClient Source() =>
        new(new LlmSettingsRepository<TestDbContext>(_context), new LlmEndpointPolicy(Options.Create(LlmFactoryBuilder.Options())),
            _services.GetRequiredService<IHttpClientFactory>(), Factory(), LlmFactoryBuilder.Usability(_protector), _rest);

    private LlmProviderSetting Provider(string providerId) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = $"https://{providerId}.example.com/v1/",
        ProtectedApiKey = _protector.Protect("key"), RequiresApiKey = true, IsEnabled = true, Priority = 1,
    };

    private static LlmModelSetting Model(string providerId, string modelId, bool isDefault) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ModelId = modelId, ModelName = modelId, ApiModelId = modelId,
        IsEnabled = true, IsDefault = isDefault,
    };
}
