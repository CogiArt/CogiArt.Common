// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The link code the owner pasted.</summary>
public sealed class AppLinkCodeInput
{
    public const int MaxCodeLength = 1000;

    [Required]
    [StringLength(MaxCodeLength)]
    public string Code { get; init; } = string.Empty;
}
