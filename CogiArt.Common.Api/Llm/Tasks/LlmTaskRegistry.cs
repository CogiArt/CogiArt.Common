// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Options;
using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Llm.Tasks;

/// <summary>
/// The tasks the app declared in its options, in declaration order. Only a declared key can be resolved, listed or set. Whether a task
/// falls back to the default model is the app's choice per task, except for <see cref="LlmTaskKeys.SpeechCorrection"/> and
/// <see cref="LlmTaskKeys.SpeechPostProcess"/>, which never do: dictated text goes only to a model the owner picked for it, and a slow
/// default model would miss its short deadline.
/// </summary>
/// <param name="options">The library options; their LLM tasks are read once</param>
public sealed class LlmTaskRegistry(IOptions<CogiArtCommonOptions> options)
{
    private readonly IReadOnlyList<KcLlmTask> _tasks = [.. options.Value.Llm.Tasks];

    public IReadOnlyList<KcLlmTask> Tasks => _tasks;

    public bool IsDeclared(string key) => _tasks.Any(task => string.Equals(task.Key, key, StringComparison.Ordinal));

    /// <summary>True when the declared task uses the default model while none of its own is usable; never for a speech task.</summary>
    /// <param name="key">A declared task key</param>
    public bool FallsBackToDefault(string key) =>
        !LlmTaskKeys.IsSpeechTask(key)
        && _tasks.Any(task => string.Equals(task.Key, key, StringComparison.Ordinal) && task.FallbackToDefault);
}