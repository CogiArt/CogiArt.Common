// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The owner's answer to the question whether the source's default model replaces the local one.</summary>
public sealed class AppLinkDefaultInput
{
    [Required]
    [StringLength(LlmFieldLimits.ModelIdLength)]
    public string ModelId { get; init; } = string.Empty;

    /// <summary>The provider name the question showed: the owner agrees to this provider's model, not to the id alone.</summary>
    [Required(AllowEmptyStrings = true)]
    [StringLength(LlmProviderRules.NameMaxLength)]
    public string Provider { get; init; } = string.Empty;

    /// <summary>The host the question showed; the same provider name at another host is another question.</summary>
    [Required(AllowEmptyStrings = true)]
    [StringLength(LlmFieldLimits.UrlLength)]
    public string Host { get; init; } = string.Empty;

    [Required]
    public bool? Adopt { get; init; }
}
