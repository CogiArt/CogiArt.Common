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
        var effective = await new LlmEffectiveModelsReader(settings, taskModels, registry, usability, rest).ReadAsync(cancellationToken);
        bool KeyUnreadable(LlmModelSetting? model) => model is not null && effective.Verdict(model) == LlmModelVerdict.KeyUnreadable;

        return registry.Tasks.Select(task =>
        {
            var fallsBack = registry.FallsBackToDefault(task.Key);
            var stored = effective.ChosenFor(task.Key);
            var answers = effective.EffectiveFor(task.Key);
            var keyUnreadableProviderId = KeyUnreadable(stored) ? stored!.ProviderId
                : answers is null && fallsBack && KeyUnreadable(effective.Default) ? effective.Default!.ProviderId
                : null;
            return new LlmTaskSummary(
                task.Key,
                task.LabelKey,
                stored?.ModelId,
                answers?.ModelId,
                answers?.ModelName,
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