// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// One language model of a provider: the owner-facing id and name, the id the provider's API knows, whether it is on, whether it is
/// the default and whether a model sync added it.
/// </summary>
public class LlmModelSetting
{
    public Guid Id { get; set; }

    [MaxLength(LlmFieldLimits.ModelIdLength)]
    public string ModelId { get; set; } = string.Empty;

    [MaxLength(LlmFieldLimits.NameLength)]
    public string ModelName { get; set; } = string.Empty;

    [MaxLength(LlmFieldLimits.ModelIdLength)]
    public string ApiModelId { get; set; } = string.Empty;

    [MaxLength(LlmFieldLimits.ProviderIdLength)]
    public string ProviderId { get; set; } = string.Empty;

    public bool IsEnabled { get; set; }

    public bool IsDefault { get; set; }

    public bool AddedBySync { get; set; }
}