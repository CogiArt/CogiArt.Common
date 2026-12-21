// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.Llm.Tasks;

/// <summary>
/// The owner's choice for one task.
/// </summary>
/// <param name="ModelId">The model id to use (an addressable id of at most <see cref="LlmFieldLimits.ModelIdLength"/> characters), or
/// null to use the default model</param>
public sealed record LlmTaskModelInput(
    [property: MaxLength(LlmFieldLimits.ModelIdLength)]
    [property: RegularExpression(LlmModelIdRules.AddressablePattern)]
    string? ModelId);
