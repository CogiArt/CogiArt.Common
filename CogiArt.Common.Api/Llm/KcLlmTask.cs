// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// One task of the app that the owner may give its own language model.
/// </summary>
/// <param name="Key">The stable kebab-case key stored in <c>llm_task_model.task_key</c></param>
/// <param name="LabelKey">The translation key of the task's label in the settings card</param>
/// <param name="FallbackToDefault">True (default) when the task uses the default model while no usable model is chosen for it; false
/// when the task then runs without a model. The library always treats it as false for <see cref="LlmTaskKeys.SpeechCorrection"/> and
/// <see cref="LlmTaskKeys.SpeechPostProcess"/></param>
public sealed record KcLlmTask(string Key, string LabelKey, bool FallbackToDefault = true);