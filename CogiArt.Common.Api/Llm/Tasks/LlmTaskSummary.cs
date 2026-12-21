// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Tasks;

/// <summary>
/// One declared task as the owner sees it: the model stored for it (also when that model is not usable right now) and the model that
/// answers today.
/// </summary>
/// <param name="TaskKey">The key the app declared</param>
/// <param name="LabelKey">The translation key of the task's label</param>
/// <param name="ModelId">The model id stored for the task, or null when the task uses the default model</param>
/// <param name="EffectiveModelId">The model id that answers today, or null when no usable model exists</param>
/// <param name="EffectiveModelName">The display name of that model, or null</param>
/// <param name="FallbackToDefault">True when the task uses the default model while none of its own is usable; false when it then runs
/// without a model (speech correction, speech post-processing)</param>
/// <param name="KeyUnreadableProviderId">The provider whose stored key no longer opens and is why the task does not run on the model
/// it would use: its own model (the task then runs on the default or, when it does not fall back, on no model), otherwise the default
/// model it falls back to (the task then runs on no model); null when no unreadable key is the cause</param>
/// <param name="FastModelRecommended">True for tasks that wait on the answer (speech correction, speech post-processing): a fast model is recommended</param>
public sealed record LlmTaskSummary(
    string TaskKey, string LabelKey, string? ModelId, string? EffectiveModelId, string? EffectiveModelName, bool FastModelRecommended,
    bool FallbackToDefault, string? KeyUnreadableProviderId = null);