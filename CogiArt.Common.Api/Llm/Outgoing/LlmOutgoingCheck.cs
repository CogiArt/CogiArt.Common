// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Tasks;

namespace CogiArt.Common.Api.Llm.Outgoing;

/// <summary>
/// Tells whether a change of the AI settings lets content out anew: for the default model or a declared task a model on the internet would
/// answer, where a local one or none answers now, or one of the linked source, where an own one answers now. It compares the models that
/// answer before and after the change, so it also sees an internet model that steps in for one that is taken away. Going back to a local
/// model and changing between own internet models let nothing out anew. A model the owner names counts also while it
/// cannot answer yet, and one that is not known counts as on the internet: it may be added before the choice is stored. It changes nothing itself.
/// </summary>
/// <param name="reader">Reads the settings as they are</param>
/// <param name="registry">The tasks the app declared</param>
/// <param name="speechOnly">Looks only at the tasks that correct dictated texts, which never take the default model; else at the default
/// model and every task</param>
internal sealed class LlmOutgoingCheck(LlmEffectiveModelsReader reader, LlmTaskRegistry registry, bool speechOnly)
{
    private const string UnknownNewModel = "";

    internal async Task<bool> OfDefaultAsync(string modelId, CancellationToken cancellationToken)
    {
        if (speechOnly)
        {
            return false;
        }

        var settings = await reader.ReadAsync(cancellationToken);
        return Model(settings, modelId) is not { } chosen
            || (!chosen.IsDefault && IsAnew(Destination(settings, settings.UsableDefault), Destination(settings, chosen)));
    }

    /// <param name="taskKey">The task</param>
    /// <param name="modelId">The model chosen for it; null takes the choice away</param>
    /// <param name="cancellationToken">Cancels the reads</param>
    internal async Task<bool> OfTaskAsync(string taskKey, string? modelId, CancellationToken cancellationToken)
    {
        if (speechOnly && !LlmTaskKeys.IsSpeechTask(taskKey))
        {
            return false;
        }

        if (modelId is null)
        {
            return await AnyAsync(settings => settings.Choices.Remove(taskKey), cancellationToken);
        }

        var settings = await reader.ReadAsync(cancellationToken);
        return registry.IsDeclared(taskKey)
            && (Model(settings, modelId) is not { } chosen
                || (chosen != settings.ChosenFor(taskKey)
                    && IsAnew(Destination(settings, settings.EffectiveFor(taskKey)), Destination(settings, chosen))));
    }

    internal Task<bool> OfModelSwitchAsync(string modelId, bool isEnabled, CancellationToken cancellationToken) =>
        AnyAsync(settings =>
        {
            if (OwnModel(settings, modelId) is { } model)
            {
                model.IsEnabled = isEnabled;
            }
        }, cancellationToken);

    internal Task<bool> OfModelRemovalAsync(string modelId, CancellationToken cancellationToken) =>
        AnyAsync(settings =>
        {
            if (OwnModel(settings, modelId) is { } model)
            {
                settings.Models.Remove(model);
            }
        }, cancellationToken);

    internal Task<bool> OfProviderRemovalAsync(string providerId, CancellationToken cancellationToken) =>
        AnyAsync(settings =>
        {
            if (OwnProvider(settings, providerId) is { } provider)
            {
                settings.Providers.Remove(provider);
            }
        }, cancellationToken);

    /// <summary>A new address or key is a matter of its own (<see cref="LlmProviderService.ChangesDestinationAsync"/>).</summary>
    internal Task<bool> OfProviderChangeAsync(string providerId, LlmProviderUpdateInput input, CancellationToken cancellationToken) =>
        AnyAsync(settings =>
        {
            if (OwnProvider(settings, providerId) is not { } provider)
            {
                return;
            }

            provider.RequiresApiKey = input.RequiresApiKey ?? provider.RequiresApiKey;
            var keyDropped = input.ClearApiKey || !provider.RequiresApiKey;
            provider.IsEnabled = input.IsEnabled || (!keyDropped && !string.IsNullOrWhiteSpace(input.ApiKey));
            if (keyDropped)
            {
                provider.ProtectedApiKey = null;
            }
        }, cancellationToken);

    /// <summary>
    /// Whether the model update could do so. It chooses a default where there is none, and switches models it added on and off; what it
    /// will find is not known before, so every one of these steps counts as possible.
    /// </summary>
    /// <param name="providerId">The one provider to update, or null for every enabled provider</param>
    /// <param name="cancellationToken">Cancels the reads</param>
    internal async Task<bool> OfModelUpdateAsync(string? providerId, CancellationToken cancellationToken)
    {
        var settings = await reader.ReadAsync(cancellationToken);
        var before = Destinations(settings);
        foreach (var provider in settings.Providers
            .Where(provider => provider is { IsEnabled: true, IsShared: false } && (providerId is null || provider.ProviderId == providerId))
            .ToList())
        {
            foreach (var model in settings.Models.Where(model => model.AddedBySync && settings.ProviderOf(model) == provider).ToList())
            {
                model.IsEnabled = !model.IsEnabled;
                var letsOut = LetsOutAnew(before, Destinations(settings));
                model.IsEnabled = !model.IsEnabled;
                if (letsOut)
                {
                    return true;
                }
            }

            if (settings.Default is not null)
            {
                continue;
            }

            var found = new LlmModelSetting
            {
                Id = Guid.NewGuid(), ModelId = UnknownNewModel, ProviderId = provider.ProviderId, IsEnabled = true, IsDefault = true,
            };
            settings.Models.Add(found);
            var choosesOutside = LetsOutAnew(before, Destinations(settings));
            settings.Models.Remove(found);
            if (choosesOutside)
            {
                return true;
            }
        }

        return false;
    }

    private async Task<bool> AnyAsync(Action<LlmEffectiveModels> change, CancellationToken cancellationToken)
    {
        var settings = await reader.ReadAsync(cancellationToken);
        var before = Destinations(settings);
        change(settings);
        return LetsOutAnew(before, Destinations(settings));
    }

    private static bool LetsOutAnew(IReadOnlyList<LlmDestination?> before, IReadOnlyList<LlmDestination?> after) =>
        before.Zip(after).Any(pair => IsAnew(pair.First, pair.Second));

    private static bool IsAnew(LlmDestination? before, LlmDestination? after) =>
        after is { IsLocal: false } && (before is null or { IsLocal: true } || (after.IsShared && !before.IsShared));

    // The default model first, then every task in its order: the same places before and after.
    private List<LlmDestination?> Destinations(LlmEffectiveModels settings) =>
        [
            speechOnly ? null : Destination(settings, settings.UsableDefault),
            .. registry.Tasks.Where(task => !speechOnly || LlmTaskKeys.IsSpeechTask(task.Key))
                .Select(task => Destination(settings, settings.EffectiveFor(task.Key))),
        ];

    private static LlmDestination? Destination(LlmEffectiveModels settings, LlmModelSetting? model) =>
        model is not null && settings.ProviderOf(model) is { } provider
            ? new LlmDestination(AppLinkLocalModelRule.IsLocal(provider.BaseUrl), provider.IsShared)
            : null;

    private static LlmModelSetting? Model(LlmEffectiveModels settings, string modelId) =>
        settings.Models.FirstOrDefault(model => string.Equals(model.ModelId, modelId, StringComparison.Ordinal));

    // Entries of the linked source are changed there; such a request is refused anyway.
    private static LlmModelSetting? OwnModel(LlmEffectiveModels settings, string modelId) =>
        Model(settings, modelId) is { } model && settings.ProviderOf(model) is not { IsShared: true } ? model : null;

    private static LlmProviderSetting? OwnProvider(LlmEffectiveModels settings, string providerId) =>
        settings.Providers.FirstOrDefault(provider =>
            string.Equals(provider.ProviderId, providerId, StringComparison.Ordinal) && !provider.IsShared);
}
