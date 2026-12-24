// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.Llm.Tasks;

/// <summary>
/// Which model answers by default and for each declared task, by the rule the resolver applies: the chosen model while it is usable, else
/// the default model where the task falls back, but never in place of a model whose provider rests. Works on what was read into it.
/// </summary>
/// <param name="providers">The stored providers</param>
/// <param name="models">The stored models</param>
/// <param name="choices">The model chosen per task, by the task's key</param>
/// <param name="resting">The ids of the providers held back until the owner confirms their address</param>
/// <param name="registry">The tasks the app declared</param>
/// <param name="usability">Decides whether a stored model can answer</param>
internal sealed class LlmEffectiveModels(
    List<LlmProviderSetting> providers,
    List<LlmModelSetting> models,
    Dictionary<string, Guid> choices,
    IReadOnlySet<string> resting,
    LlmTaskRegistry registry,
    LlmModelUsability usability)
{
    internal List<LlmProviderSetting> Providers => providers;

    internal List<LlmModelSetting> Models => models;

    internal Dictionary<string, Guid> Choices => choices;

    internal LlmModelSetting? Default => models.FirstOrDefault(model => model.IsDefault);

    internal LlmModelSetting? UsableDefault => Usable(Default);

    internal LlmProviderSetting? ProviderOf(LlmModelSetting model) =>
        providers.FirstOrDefault(provider => string.Equals(provider.ProviderId, model.ProviderId, StringComparison.Ordinal));

    internal LlmModelSetting? ChosenFor(string taskKey) =>
        choices.TryGetValue(taskKey, out var id) ? models.FirstOrDefault(model => model.Id == id) : null;

    internal LlmModelSetting? EffectiveFor(string taskKey)
    {
        var chosen = ChosenFor(taskKey);
        return Usable(chosen)
            ?? (registry.FallsBackToDefault(taskKey) && (chosen is null || !resting.Contains(chosen.ProviderId)) ? UsableDefault : null);
    }

    internal LlmModelVerdict Verdict(LlmModelSetting model) =>
        resting.Contains(model.ProviderId) ? LlmModelVerdict.NotUsable : usability.Judge(model, ProviderOf(model));

    private LlmModelSetting? Usable(LlmModelSetting? model) =>
        model is not null && Verdict(model) == LlmModelVerdict.Usable ? model : null;
}
