// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.LlmSpeech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.LlmSpeech;

/// <summary>
/// The default cloud speech providers of an app that keeps its keys in the library's provider table (the reference app's tests ported):
/// a cloud model can be used only when its own provider is stored, switched on and holds a key (also when it is stored as needing none),
/// and its client carries the provider's base address and key header from the stored key, never the key in a log line.
/// </summary>
[TestFixture]
[NonParallelizable]
public class StoredKeyCloudSpeechProviderClientTests
{
    private const string Key = "cloud-stt-key-4b2a";

    private DataProtectionSecretProtector _protector = null!;
    private LogCapture _logs = null!;
    private ScriptedLlmHttpClientCustomizer _customizer = null!;
    private ServiceProvider _services = null!;
    private TestDbContext _context = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _protector = LlmFactoryBuilder.Protector();
        _logs = new LogCapture();
        _customizer = new ScriptedLlmHttpClientCustomizer { Respond = _ => new HttpResponseMessage(HttpStatusCode.OK) };
        _services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(_logs)).SetMinimumLevel(LogLevel.Trace))
            .AddSingleton(Options.Create(LlmFactoryBuilder.Options()))
            .AddSingleton<ILlmHttpClientCustomizer>(_customizer)
            .AddCogiArtCommonLlmHttpClients()
            .BuildServiceProvider();
        _context = TestDatabase.CreateContext();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _context.DisposeAsync();
        await _services.DisposeAsync();
    }

    [Test]
    public async Task Only_models_whose_provider_is_on_and_has_its_key_are_usable()
    {
        await AddAsync(Provider(CloudSpeechModels.GroqProviderId));
        await AddAsync(Provider(LlmProviderIds.OpenAi, hasKey: false));
        await AddAsync(Provider(LlmProviderIds.Mistral, isEnabled: false));
        await AddAsync(Provider(LlmProviderIds.Anthropic));
        var source = Source();

        (await source.ListUsableProviderIdsAsync(CancellationToken.None)).ShouldBe([CloudSpeechModels.GroqProviderId]);
        (await new CloudSpeechProviders(source).ListUsableAsync(CancellationToken.None)).ShouldBe([SpeechModelIds.CloudGroq]);
        (await source.CreateClientAsync(LlmProviderIds.OpenAi, CancellationToken.None)).ShouldBeNull();
        (await source.CreateClientAsync(LlmProviderIds.Mistral, CancellationToken.None)).ShouldBeNull();
        (await source.CreateClientAsync(LlmProviderIds.Anthropic, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_provider_without_a_stored_key_is_not_usable_for_speech_even_if_no_key_is_required()
    {
        var provider = Provider(CloudSpeechModels.GroqProviderId, hasKey: false);
        provider.RequiresApiKey = false;
        await AddAsync(provider);

        (await Source().ListUsableProviderIdsAsync(CancellationToken.None)).ShouldBeEmpty();
        (await Source().CreateClientAsync(CloudSpeechModels.GroqProviderId, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public void Every_cloud_choice_has_its_model_and_no_local_model_counts_as_cloud()
    {
        CloudSpeechModels.All.Select(model => model.Id).ShouldBe(SpeechModelIds.CloudChoices);
        SpeechModelIds.IsCloud(SpeechModelIds.Recognition).ShouldBeFalse();
        SpeechModelIds.IsCloud(SpeechModelIds.Ribbon).ShouldBeFalse();
        CloudSpeechModels.All.Select(model => model.ProviderId).ShouldBeSubsetOf(KnownLlmProviderCatalog.Entries.Select(entry => entry.ProviderId));
    }

    [Test]
    public async Task The_cloud_client_carries_the_base_address_and_the_auth_header_and_no_key_in_a_log()
    {
        await AddAsync(Provider(CloudSpeechModels.GroqProviderId));

        using var client = (await Source().CreateClientAsync(CloudSpeechModels.GroqProviderId, CancellationToken.None)).ShouldNotBeNull();
        using var response = await client.GetAsync("audio/transcriptions");

        client.BaseAddress.ShouldBe(new Uri("https://api.groq.com/openai/v1/"));
        client.DefaultRequestHeaders.Authorization!.Parameter.ShouldBe(Key);
        _customizer.Requests.ShouldBe([(LlmHttpClientNames.CloudStt, new Uri("https://api.groq.com/openai/v1/audio/transcriptions"))]);
        string.Join("\n", _logs.AllText).ShouldNotContain(Key);
    }

    [Test]
    public async Task An_undecryptable_key_gives_no_client()
    {
        var provider = Provider(CloudSpeechModels.GroqProviderId);
        provider.ProtectedApiKey = "not-a-protected-payload";
        await AddAsync(provider);
        var source = Source();

        (await source.CreateClientAsync(CloudSpeechModels.GroqProviderId, CancellationToken.None)).ShouldBeNull();
        string.Join("\n", _logs.AllText).ShouldNotContain("not-a-protected-payload");
    }

    [Test]
    public async Task A_provider_whose_stored_key_no_longer_opens_is_not_offered_for_speech()
    {
        var provider = Provider(CloudSpeechModels.GroqProviderId);
        provider.ProtectedApiKey = LlmFactoryBuilder.Protector().Protect(Key);
        await AddAsync(provider);
        var source = Source();

        (await source.ListUsableProviderIdsAsync(CancellationToken.None)).ShouldBeEmpty();
        (await new CloudSpeechProviders(source).ListUsableAsync(CancellationToken.None)).ShouldBeEmpty();
        (await source.CreateClientAsync(CloudSpeechModels.GroqProviderId, CancellationToken.None)).ShouldBeNull();
    }

    private StoredKeyCloudSpeechProviderClient Source()
    {
        var settings = new LlmSettingsRepository<TestDbContext>(_context);
        var factory = LlmFactoryBuilder.Factory(
            _services, _context, _protector, _services.GetRequiredService<ILogger<LlmProviderFactory>>(), settings);
        return new StoredKeyCloudSpeechProviderClient(
            settings,
            new LlmEndpointPolicy(Options.Create(LlmFactoryBuilder.Options())),
            _services.GetRequiredService<IHttpClientFactory>(),
            factory,
            LlmFactoryBuilder.Usability(_protector),
            new NoLlmProviderRest());
    }

    private async Task AddAsync(LlmProviderSetting provider)
    {
        _context.Set<LlmProviderSetting>().Add(provider);
        await _context.SaveChangesAsync();
    }

    private LlmProviderSetting Provider(string providerId, bool hasKey = true, bool isEnabled = true) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId,
        BaseUrl = providerId == CloudSpeechModels.GroqProviderId ? "https://api.groq.com/openai/v1/" : $"https://{providerId}.example/v1/",
        ProtectedApiKey = hasKey ? _protector.Protect(Key) : null, RequiresApiKey = true, IsEnabled = isEnabled, Priority = 1,
    };
}
