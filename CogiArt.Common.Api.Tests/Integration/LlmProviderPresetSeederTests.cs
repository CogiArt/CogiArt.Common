// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

[TestFixture]
[NonParallelizable]
public class LlmProviderPresetSeederTests
{
    private const int PresetCount = 8;
    private const string ExistingProtectedKey = "protected-key-kept";

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Seeding_twice_adds_each_preset_once_disabled_and_without_key()
    {
        await SeedAsync();
        await SeedAsync();

        await using var check = TestDatabase.CreateContext();
        var providers = await check.Set<LlmProviderSetting>().ToListAsync();
        providers.Count.ShouldBe(PresetCount);
        providers.ShouldAllBe(provider => !provider.IsEnabled && provider.ProtectedApiKey == null);
        providers.Single(provider => provider.ProviderId == LlmProviderIds.Ollama).RequiresApiKey.ShouldBeFalse();
        providers.Single(provider => provider.ProviderId == LlmProviderIds.Anthropic).ApiVersion.ShouldBe("2023-06-01");
        var qwen = providers.Single(provider => provider.ProviderId == LlmProviderIds.Qwen);
        qwen.ProviderName.ShouldBe("Qwen Cloud");
        qwen.BaseUrl.ShouldBe("https://token-plan.maas.qwencloudapi.com/compatible-mode/v1/");
        qwen.RequiresApiKey.ShouldBeTrue();
        var groq = providers.Single(provider => provider.ProviderId == LlmProviderIds.Groq);
        (groq.ProviderName, groq.BaseUrl, groq.RequiresApiKey).ShouldBe(("Groq", "https://api.groq.com/openai/v1/", true));
        providers.ShouldAllBe(provider => provider.Priority == LlmProviderRules.DefaultPriority);
        (await check.Set<LlmModelSetting>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_preset_the_owner_deleted_is_not_added_again_by_the_next_start()
    {
        await SeedAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<LlmProviderSetting>().Where(provider => provider.ProviderId == LlmProviderIds.OpenAi).ExecuteDeleteAsync();
        }

        await SeedAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.Set<LlmProviderSetting>().CountAsync()).ShouldBe(PresetCount - 1);
        (await check.Set<LlmProviderSetting>().AnyAsync(provider => provider.ProviderId == LlmProviderIds.OpenAi)).ShouldBeFalse();
    }

    [Test]
    public async Task An_existing_provider_is_left_untouched_and_no_preset_is_added_beside_it()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.Set<LlmProviderSetting>().Add(new LlmProviderSetting
            {
                Id = Guid.NewGuid(), ProviderId = LlmProviderIds.DeepSeek, ProviderName = "DeepSeek",
                BaseUrl = "https://api.deepseek.com/v1/", ProtectedApiKey = ExistingProtectedKey, RequiresApiKey = true, IsEnabled = true,
            });
            await context.SaveChangesAsync();
        }

        await SeedAsync();

        await using var check = TestDatabase.CreateContext();
        var deepSeek = await check.Set<LlmProviderSetting>().SingleAsync(provider => provider.ProviderId == LlmProviderIds.DeepSeek);
        deepSeek.ProtectedApiKey.ShouldBe(ExistingProtectedKey);
        deepSeek.IsEnabled.ShouldBeTrue();
        (await check.Set<LlmProviderSetting>().CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task All_eight_presets_pass_the_endpoint_rule_with_and_without_a_key()
    {
        await SeedAsync();

        await using var check = TestDatabase.CreateContext();
        var providers = await check.Set<LlmProviderSetting>().ToListAsync();
        providers.Count.ShouldBe(PresetCount);
        foreach (var provider in providers)
        {
            LlmProviderEndpointRule.IsAllowed(provider.BaseUrl, provider.RequiresApiKey, hasApiKey: false)
                .ShouldBeTrue(provider.ProviderId);
            LlmProviderEndpointRule.IsAllowed(provider.BaseUrl, provider.RequiresApiKey, hasApiKey: provider.RequiresApiKey)
                .ShouldBeTrue(provider.ProviderId);
        }
    }

    private static async Task SeedAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await new LlmProviderPresetSeeder(new LlmSettingsRepository<TestDbContext>(context)).SeedAsync(CancellationToken.None);
    }
}
