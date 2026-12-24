// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.Llm;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The owner's yes to a provider that rests, naming the address that was shown.</summary>
public sealed class AppLinkConfirmHostInput
{
    [Required]
    [MaxLength(LlmFieldLimits.ProviderIdLength)]
    public string ProviderId { get; set; } = string.Empty;

    [Required]
    [MaxLength(LlmFieldLimits.UrlLength)]
    public string Host { get; set; } = string.Empty;
}
