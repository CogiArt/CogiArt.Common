// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The tag of the preview the owner confirmed.</summary>
public sealed class AppLinkApplyInput
{
    [Required]
    [StringLength(AppLinkLimits.HashLength)]
    public string ContentTag { get; init; } = string.Empty;
}
