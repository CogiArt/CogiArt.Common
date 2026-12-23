// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The body of "adopt": the copies to keep. Every other copy is deleted.</summary>
public sealed class AppLinkAdoptInput
{
    [Required]
    public List<AppLinkAdoptedProvider> Providers { get; set; } = [];
}
