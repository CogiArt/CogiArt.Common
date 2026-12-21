// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.Llm.Tasks;

public interface ILlmTaskModelRepository
{
    Task<List<LlmTaskModel>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The model chosen for the task, or null without a row.</summary>
    Task<LlmModelSetting?> FindModelOfTaskAsync(string taskKey, CancellationToken cancellationToken);

    /// <summary>Stores the model of the task, replacing an earlier choice. Returns false and stores nothing when the model no longer exists.</summary>
    Task<bool> UpsertAsync(string taskKey, Guid modelSettingId, DateTime updatedUtc, CancellationToken cancellationToken);

    /// <summary>Removes the choice of the task; the task then uses the default model.</summary>
    Task RemoveAsync(string taskKey, CancellationToken cancellationToken);
}