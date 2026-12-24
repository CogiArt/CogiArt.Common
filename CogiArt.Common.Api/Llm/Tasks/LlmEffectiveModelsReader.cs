// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.Llm.Tasks;

/// <summary>Reads the stored providers, models and task choices, untracked, into an <see cref="LlmEffectiveModels"/>.</summary>
/// <param name="settings">Stored providers and models</param>
/// <param name="taskModels">The model chosen per task</param>
/// <param name="registry">The tasks the app declared</param>
/// <param name="usability">Decides whether a stored model can answer</param>
/// <param name="rest">Says which providers are held back</param>
internal sealed class LlmEffectiveModelsReader(
    ILlmSettingsRepository settings,
    ILlmTaskModelRepository taskModels,
    LlmTaskRegistry registry,
    LlmModelUsability usability,
    ILlmProviderRest rest)
{
    internal async Task<LlmEffectiveModels> ReadAsync(CancellationToken cancellationToken)
    {
        var choices = (await taskModels.ListAsync(cancellationToken))
            .ToDictionary(row => row.TaskKey, row => row.ModelSettingId, StringComparer.Ordinal);
        var models = await settings.ListModelsAsync(cancellationToken);
        var providers = await settings.ListProvidersAsync(cancellationToken);
        var resting = new HashSet<string>(StringComparer.Ordinal);
        foreach (var provider in providers)
        {
            if (await rest.IsRestingAsync(provider, cancellationToken))
            {
                resting.Add(provider.ProviderId);
            }
        }

        return new LlmEffectiveModels(providers, models, choices, resting, registry, usability);
    }
}
