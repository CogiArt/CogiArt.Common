// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// A model the owner adds to a stored provider.
/// </summary>
/// <param name="ModelId">The app's id of the model, also a path segment of the model routes</param>
/// <param name="ModelName">Display name</param>
/// <param name="ApiModelId">The provider's id of the model</param>
/// <param name="ProviderId">The stored provider</param>
public sealed class LlmModelInput
{
    [Required]
    [MaxLength(LlmFieldLimits.ModelIdLength)]
    [RegularExpression(LlmModelIdRules.AddressablePattern)]
    public string ModelId { get; set; } = string.Empty;

    [Required]
    [MaxLength(LlmFieldLimits.NameLength)]
    public string ModelName { get; set; } = string.Empty;

    [Required]
    [MaxLength(LlmFieldLimits.ModelIdLength)]
    public string ApiModelId { get; set; } = string.Empty;

    [Required]
    [MaxLength(LlmFieldLimits.ProviderIdLength)]
    public string ProviderId { get; set; } = string.Empty;
}
