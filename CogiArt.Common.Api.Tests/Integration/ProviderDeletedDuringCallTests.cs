// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// A caller resolves the default model and its provider once and keeps them in memory (ported from the app's pass test): the owner
/// switching the default and deleting the old provider meanwhile neither breaks the call nor changes the model it uses.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ProviderDeletedDuringCallTests
{
    private const string OldProviderId = "old-provider";
    private const string NewProviderId = "new-provider";
    private const string OldApiModelId = "old-api-model";
    private const string CompletionJson =
        """{"choices":[{"index":0,"message":{"role":"assistant","content":"hello"},"finish_reason":"stop"}],"usage":{"prompt_tokens":3,"completion_tokens":1,"total_tokens":4}}""";

    private TestDbContext _context = null!;
    private ISecretProtector _protector = null!;
    private StubHttpMessageHandler _handler = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _protector = LlmFactoryBuilder.Protector();
        _context.Set<LlmProviderSetting>().AddRange(Provider(OldProviderId), Provider(NewProviderId));
        await _context.SaveChangesAsync();
        _context.Set<LlmModelSetting>().AddRange(
            Model("old-model", OldApiModelId, OldProviderId, isDefault: true), Model("new-model", "new-api-model", NewProviderId, isDefault: false));
        await _context.SaveChangesAsync();
        _handler = new StubHttpMessageHandler(CompletionJson);
        var services = new ServiceCollection().AddLlmTestServices();
        services.AddHttpClient(LlmHttpClientNames.Llm).ConfigurePrimaryHttpMessageHandler(() => _handler);
        _services = services.BuildServiceProvider();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        await _context.DisposeAsync();
        _handler.Dispose();
    }

    [Test]
    public async Task Deleting_the_old_provider_mid_call_keeps_the_caller_on_its_model()
    {
        var llm = (await LlmFactoryBuilder.Factory(_services, _context, _protector, NullLogger<LlmProviderFactory>.Instance)
            .ResolveDefaultAsync(CancellationToken.None)).ShouldNotBeNull();
        await using (var owner = TestDatabase.CreateContext())
        {
            var repository = new LlmSettingsRepository<TestDbContext>(owner);
            (await repository.SetDefaultModelAsync("new-model", CancellationToken.None)).ShouldBeTrue();
            (await repository.RemoveProviderAsync(OldProviderId, CancellationToken.None)).ShouldBe(DeleteLlmProviderResult.Deleted);
        }

        var response = await llm.Provider.ProcessAsync(new LLMProviderRequest { Message = "hi", ModelId = llm.ApiModelId });

        response.Success.ShouldBeTrue();
        llm.ApiModelId.ShouldBe(OldApiModelId);
        await using var check = TestDatabase.CreateContext();
        (await check.Set<LlmProviderSetting>().AnyAsync(provider => provider.ProviderId == OldProviderId)).ShouldBeFalse();
    }

    private LlmProviderSetting Provider(string providerId) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = "https://llm.test/v1/",
        ProtectedApiKey = _protector.Protect("provider-key"), RequiresApiKey = true, IsEnabled = true,
        Priority = LlmProviderRules.DefaultPriority,
    };

    private static LlmModelSetting Model(string modelId, string apiModelId, string providerId, bool isDefault) => new()
    {
        Id = Guid.NewGuid(), ModelId = modelId, ModelName = modelId, ApiModelId = apiModelId, ProviderId = providerId,
        IsEnabled = true, IsDefault = isDefault,
    };
}
