// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using CogiArt.Common.Api.AppLink;

namespace CogiArt.Common.Api.Profile;

/// <summary>A new name; an empty one removes it.</summary>
public sealed class ProfileNameInput
{
    [Required(AllowEmptyStrings = true)]
    [MaxLength(AppLinkLimits.NameLength)]
    public string Name { get; set; } = string.Empty;
}
