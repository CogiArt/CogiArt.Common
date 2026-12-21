// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Clients.Anthropic;
using CogiArt.Common.Api.Llm.Clients.Gemini;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

[TestFixture]
public class LlmProviderTypeResolutionTests
{
    private const string ApiKey = "test-key";
    private const string ApiModelId = "test-model";

    private TestDbContext _context = null!;
    private DataProtectionSecretProtector _protector = null!;
    private ServiceProvider _services = null!;
    private LlmProviderFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _protector = LlmFactoryBuilder.Protector();

        var services = new ServiceCollection();
        services.AddLlmTestServices();
        services.AddHttpClient(LlmHttpClientNames.Llm);
        _services = services.BuildServiceProvider();

        var repository = new LlmSettingsRepository<TestDbContext>(_context);
        await new LlmProviderPresetSeeder(repository).SeedAsync(CancellationToken.None);
        _factory = LlmFactoryBuilder.Factory(_services, _context, _protector, NullLogger<LlmProviderFactory>.Instance);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _context.DisposeAsync();
        await _services.DisposeAsync();
    }

    [TestCase(LlmProviderIds.OpenAi, typeof(OpenAiLlmProviderClient))]
    [TestCase(LlmProviderIds.Anthropic, typeof(AnthropicLlmProviderClient))]
    [TestCase(LlmProviderIds.Google, typeof(GeminiLlmProviderClient))]
    [TestCase(LlmProviderIds.Mistral, typeof(MistralLlmProviderClient))]
    [TestCase(LlmProviderIds.DeepSeek, typeof(DeepSeekLlmProviderClient))]
    [TestCase(LlmProviderIds.Ollama, typeof(GenericOpenAiCompatibleLlmProviderClient))]
    public async Task Every_seeded_provider_id_resolves_to_its_provider_type(string providerId, Type expectedType)
    {
        var provider = _context.Set<LlmProviderSetting>().Single(setting => setting.ProviderId == providerId);
        provider.IsEnabled = true;
        provider.ProtectedApiKey = provider.RequiresApiKey ? _protector.Protect(ApiKey) : null;
        _context.Set<LlmModelSetting>().Add(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "default", ModelName = "Default", ApiModelId = ApiModelId,
            ProviderId = providerId, IsEnabled = true, IsDefault = true,
        });
        await _context.SaveChangesAsync();

        var llm = await _factory.ResolveDefaultAsync(CancellationToken.None);

        llm.ShouldNotBeNull();
        llm.Provider.GetType().ShouldBe(expectedType);
        llm.Provider.ProviderId.ShouldBe(providerId);
    }
}
