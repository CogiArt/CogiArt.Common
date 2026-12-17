// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Llm;

/// <summary>
/// One task of the app that the owner may give its own language model.
/// </summary>
/// <param name="Key">The stable kebab-case key stored in <c>llm_task_model.task_key</c></param>
/// <param name="LabelKey">The translation key of the task's label in the settings card</param>
public sealed record KcLlmTask(string Key, string LabelKey);