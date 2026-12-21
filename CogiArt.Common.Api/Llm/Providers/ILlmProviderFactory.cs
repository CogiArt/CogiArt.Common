// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Providers;

public interface ILlmProviderFactory
{
    /// <summary>
    /// Builds the provider of the default model, or returns null when no usable default model is configured.
    /// </summary>
    Task<ConfiguredLlm?> ResolveDefaultAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Builds the provider of the model the owner chose for a task; without a choice, or when the chosen model is not usable right
    /// now, the default model when the task falls back to it (<see cref="KcLlmTask.FallbackToDefault"/>), else null (always null for
    /// the speech correction). Throws <see cref="ArgumentException"/> for a key the app did not declare.
    /// </summary>
    /// <param name="taskKey">A task key the app declared in its options</param>
    Task<ConfiguredLlm?> ResolveForTaskAsync(string taskKey, CancellationToken cancellationToken);
}