// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// Adds the provider presets (<see cref="LlmProviderPresets.All"/>), disabled and without key, only while no provider is stored at all
/// (the first start), so a preset the owner deleted does not come back at the next start. Existing providers are never changed. No
/// models are seeded: model ids go stale, so the owner adds the model they want or runs the model update. The app calls
/// <see cref="SeedAsync"/> at start.
/// </summary>
/// <param name="repository">Reads and adds the stored providers</param>
public sealed class LlmProviderPresetSeeder(ILlmSettingsRepository repository)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if ((await repository.ListProvidersAsync(cancellationToken)).Count > 0)
        {
            return;
        }

        var presets = LlmProviderPresets.All
            .Select(preset => new LlmProviderSetting
            {
                Id = Guid.NewGuid(),
                ProviderId = preset.ProviderId,
                ProviderName = preset.ProviderName,
                BaseUrl = preset.BaseUrl,
                ApiVersion = preset.ApiVersion,
                RequiresApiKey = preset.RequiresApiKey,
                IsEnabled = false,
                Priority = LlmProviderRules.DefaultPriority,
            })
            .ToList();

        await repository.AddProvidersAsync(presets, cancellationToken);
    }
}