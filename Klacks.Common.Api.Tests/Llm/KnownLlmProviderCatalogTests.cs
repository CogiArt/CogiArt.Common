// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm.Settings;
using Klacks.Common.Api.Tests.Integration;
using Shouldly;

namespace Klacks.Common.Api.Tests.Llm;

/// <summary>
/// The Qwen entry of the provider catalog points to the Token Plan address of Qwen Cloud, which issues the Qwen keys now, and the
/// Qwen Cloud preset is seeded with the same address.
/// </summary>
[TestFixture]
public class KnownLlmProviderCatalogTests
{
    private const string QwenId = "qwen";
    private const string QwenTokenPlanEndpoint = "https://token-plan.maas.qwencloudapi.com/compatible-mode/v1/";

    [Test]
    public void The_qwen_entry_is_qwen_cloud_with_the_token_plan_endpoint()
    {
        var qwen = KnownLlmProviderCatalog.Entries.Single(entry => entry.ProviderId == QwenId);

        qwen.ProviderName.ShouldBe("Qwen Cloud");
        qwen.BaseUrl.ShouldBe(QwenTokenPlanEndpoint);
        qwen.DocsUrl.ShouldBe("https://docs.qwencloud.com/developer-guides/getting-started/introduction");
        qwen.RequiresApiKey.ShouldBeTrue();
    }

    [Test]
    public void The_qwen_preset_uses_the_catalog_endpoint()
    {
        var preset = LlmProviderPresets.PresetBaseUrl(LlmProviderIds.Qwen).ShouldNotBeNull();

        preset.ShouldBe(KnownLlmProviderCatalog.Entries.Single(entry => entry.ProviderId == QwenId).BaseUrl);
    }
}
