// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.Llm;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>One copy the owner keeps, with the address they were shown for it.</summary>
public sealed class AppLinkAdoptedProvider
{
    [Required]
    public string ProviderId { get; set; } = string.Empty;

    [Required]
    [MaxLength(LlmFieldLimits.UrlLength)]
    public string Address { get; set; } = string.Empty;
}
