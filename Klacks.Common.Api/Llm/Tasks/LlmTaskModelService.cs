// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm.Settings;

namespace Klacks.Common.Api.Llm.Tasks;

/// <summary>
/// Lists the declared tasks with their stored and effective model, and stores the owner's choice for a task. A model can only be
/// chosen while it is usable; a choice that later stops being usable stays stored and the default model answers instead.
/// The effective model is judged by the stored settings (model and provider on, key present, endpoint allowed); a stored key that no
/// longer opens only shows when the task is resolved.
/// </summary>
/// <param name="settings">Stored providers and models</param>
/// <param name="taskModels">The model chosen per task</param>
/// <param name="registry">The tasks the app declared</param>
/// <param name="endpointPolicy">Decides whether a stored model and provider are usable</param>
/// <param name="timeProvider">Stamps the time of a choice</param>
public sealed class LlmTaskModelService(
    ILlmSettingsRepository settings,
    ILlmTaskModelRepository taskModels,
    LlmTaskRegistry registry,
    LlmEndpointPolicy endpointPolicy,
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<LlmTaskSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var rows = (await taskModels.ListAsync(cancellationToken)).ToDictionary(row => row.TaskKey, StringComparer.Ordinal);
        var models = (await settings.ListModelsAsync(cancellationToken)).ToDictionary(model => model.Id);
        var providers = (await settings.ListProvidersAsync(cancellationToken)).ToDictionary(provider => provider.ProviderId, StringComparer.Ordinal);

        bool IsUsable(LlmModelSetting model) =>
            providers.TryGetValue(model.ProviderId, out var provider) && endpointPolicy.IsUsable(model, provider);

        var usableDefault = models.Values.FirstOrDefault(model => model.IsDefault && IsUsable(model));
        return registry.Tasks.Select(task =>
        {
            var stored = rows.TryGetValue(task.Key, out var row) ? models.GetValueOrDefault(row.ModelSettingId) : null;
            var effective = stored is not null && IsUsable(stored) ? stored : usableDefault;
            return new LlmTaskSummary(
                task.Key,
                task.LabelKey,
                stored?.ModelId,
                effective?.ModelId,
                effective?.ModelName,
                string.Equals(task.Key, LlmTaskKeys.SpeechCorrection, StringComparison.Ordinal));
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
        if (provider is null || !endpointPolicy.IsUsable(model, provider))
        {
            return SetLlmTaskModelResult.ModelNotUsable;
        }

        return await taskModels.UpsertAsync(taskKey, model.Id, timeProvider.GetUtcNow().UtcDateTime, cancellationToken)
            ? SetLlmTaskModelResult.Done
            : SetLlmTaskModelResult.ModelNotUsable;
    }
}