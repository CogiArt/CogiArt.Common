// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Confirm;

/// <summary>
/// The yes of the owner.
/// </summary>
/// <param name="Tag">The tag that came with what was shown</param>
public sealed class KcConfirmInput
{
    [Required]
    [MaxLength(KcConfirmRoutes.MaxTagLength)]
    public string Tag { get; set; } = string.Empty;
}
