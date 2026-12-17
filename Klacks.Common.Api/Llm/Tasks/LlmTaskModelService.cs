// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm.Providers;
using Klacks.Common.Api.Llm.Settings;

namespace Klacks.Common.Api.Llm.Tasks;

/// <summary>
/// Lists the declared tasks with their stored and effective model, and stores the owner's choice for a task. A model can only be
/// chosen while it is usable; a choice that later stops being usable stays stored and the default model answers instead, unless the
/// task does not fall back (the speech correction): then no model answers.
/// The effective model is decided by <see cref="LlmModelUsability"/>, the same rule the resolver applies (model and provider on, key
/// present when required, endpoint allowed, stored key still opens), so the list shows the model that would answer.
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
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<LlmTaskSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var rows = (await taskModels.ListAsync(cancellationToken)).ToDictionary(row => row.TaskKey, StringComparer.Ordinal);
        var models = (await settings.ListModelsAsync(cancellationToken)).ToDictionary(model => model.Id);
        var providers = (await settings.ListProvidersAsync(cancellationToken)).ToDictionary(provider => provider.ProviderId, StringComparer.Ordinal);

        var verdicts = new Dictionary<Guid, bool>();
        bool IsUsable(LlmModelSetting model)
        {
            if (!verdicts.TryGetValue(model.Id, out var usable))
            {
                usable = usability.TryOpen(model, providers.GetValueOrDefault(model.ProviderId), out _);
                verdicts[model.Id] = usable;
            }

            return usable;
        }

        var usableDefault = models.Values.FirstOrDefault(model => model.IsDefault && IsUsable(model));
        return registry.Tasks.Select(task =>
        {
            var stored = rows.TryGetValue(task.Key, out var row) ? models.GetValueOrDefault(row.ModelSettingId) : null;
            var effective = stored is not null && IsUsable(stored) ? stored
                : registry.FallsBackToDefault(task.Key) ? usableDefault
                : null;
            return new LlmTaskSummary(
                task.Key,
                task.LabelKey,
                stored?.ModelId,
                effective?.ModelId,
                effective?.ModelName,
                string.Equals(task.Key, LlmTaskKeys.SpeechCorrection, StringComparison.Ordinal),
                registry.FallsBackToDefault(task.Key));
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