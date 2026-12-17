// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Llm.Tasks;

/// <summary>
/// The owner's choice for one task.
/// </summary>
/// <param name="ModelId">The model id to use, or null to use the default model</param>
public sealed record LlmTaskModelInput(string? ModelId);