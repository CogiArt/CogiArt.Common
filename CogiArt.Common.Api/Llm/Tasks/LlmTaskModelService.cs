// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.Llm.Tasks;

/// <summary>
/// Lists the declared tasks with their stored and effective model, and stores the owner's choice for a task. A model can only be
/// chosen while it is usable; a choice that later stops being usable stays stored and the default model answers instead, unless the
/// task does not fall back (the speech tasks): then no model answers.
/// The effective model is decided by <see cref="LlmModelUsability"/>, the same rule the resolver applies (model and provider on, key
/// present when required, endpoint allowed, stored key still opens), so the list shows the model that would answer. When a stored key
/// that no longer opens is why the task does not run on its own or on the default model, the list names that provider
/// (<see cref="LlmTaskSummary.KeyUnreadableProviderId"/>).
/// </summary>
/// <param name="settings">Stored providers and models</param>
/// <param name="taskModels">The model chosen per task</param>
/// <param name="registry">The tasks the app declared</param>
/// <param name="usability">Decides whether a stored model can answer, as the resolver does</param>
/// <param name="timeProvider">Stamps the time of a choice</param>
public sealed class LlmTaskModelService(
    ILlmSettingsRepository settings,
    ILlmTaskModelRepository taskModels,
    LlmTaskRegistry registry,
    LlmModelUsability usability,
    TimeProvider timeProvider, ILlmProviderRest rest)
{
    public async Task<IReadOnlyList<LlmTaskSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var rows = (await taskModels.ListAsync(cancellationToken)).ToDictionary(row => row.TaskKey, StringComparer.Ordinal);
        var models = (await settings.ListModelsAsync(cancellationToken)).ToDictionary(model => model.Id);
        var providers = (await settings.ListProvidersAsync(cancellationToken)).ToDictionary(provider => provider.ProviderId, StringComparer.Ordinal);

        var resting = new HashSet<string>(StringComparer.Ordinal);
        foreach (var provider in providers.Values)
        {
            if (await rest.IsRestingAsync(provider, cancellationToken))
            {
                resting.Add(provider.ProviderId);
            }
        }

        var verdicts = new Dictionary<Guid, LlmModelVerdict>();
        LlmModelVerdict Verdict(LlmModelSetting model)
        {
            if (!verdicts.TryGetValue(model.Id, out var verdict))
            {
                verdict = resting.Contains(model.ProviderId)
                    ? LlmModelVerdict.NotUsable
                    : usability.Judge(model, providers.GetValueOrDefault(model.ProviderId));
                verdicts[model.Id] = verdict;
            }

            return verdict;
        }

        bool KeyUnreadable(LlmModelSetting? model) => model is not null && Verdict(model) == LlmModelVerdict.KeyUnreadable;

        var defaultModel = models.Values.FirstOrDefault(model => model.IsDefault);
        var usableDefault = defaultModel is not null && Verdict(defaultModel) == LlmModelVerdict.Usable ? defaultModel : null;
        return registry.Tasks.Select(task =>
        {
            var fallsBack = registry.FallsBackToDefault(task.Key);
            var stored = rows.TryGetValue(task.Key, out var row) ? models.GetValueOrDefault(row.ModelSettingId) : null;
            var effective = stored is not null && Verdict(stored) == LlmModelVerdict.Usable ? stored
                : fallsBack && (stored is null || !resting.Contains(stored.ProviderId)) ? usableDefault
                : null;
            var keyUnreadableProviderId = KeyUnreadable(stored) ? stored!.ProviderId
                : effective is null && fallsBack && KeyUnreadable(defaultModel) ? defaultModel!.ProviderId
                : null;
            return new LlmTaskSummary(
                task.Key,
                task.LabelKey,
                stored?.ModelId,
                effective?.ModelId,
                effective?.ModelName,
                LlmTaskKeys.IsSpeechTask(task.Key),
                fallsBack,
                keyUnreadableProviderId);
        }).ToList();
    }

    public async Task<SetLlmTaskModelResult> SetAsync(string taskKey, string? modelId, CancellationToken cancellationToken)
    {
        if (!registry.IsDeclared(taskKey))
        {
            return SetLlmTaskModelResult.UnknownTask;
        }

        if (modelId is null)
        {
            await taskModels.RemoveAsync(taskKey, cancellationToken);
            return SetLlmTaskModelResult.Done;
        }

        var model = await settings.FindModelAsync(modelId, cancellationToken);
        if (model is null)
        {
            return SetLlmTaskModelResult.UnknownModel;
        }

        var provider = await settings.FindProviderAsync(model.ProviderId, cancellationToken);
        if (!usability.TryOpen(model, provider, out _))
        {
            return SetLlmTaskModelResult.ModelNotUsable;
        }

        return await taskModels.UpsertAsync(taskKey, model.Id, timeProvider.GetUtcNow().UtcDateTime, cancellationToken)
            ? SetLlmTaskModelResult.Done
            : SetLlmTaskModelResult.ModelNotUsable;
    }
}