// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.Llm;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The owner's answer to the question whether the source's default model replaces the local one.</summary>
public sealed class AppLinkDefaultInput
{
    [Required]
    [StringLength(LlmFieldLimits.ModelIdLength)]
    public string ModelId { get; init; } = string.Empty;

    [Required]
    public bool? Adopt { get; init; }
}
