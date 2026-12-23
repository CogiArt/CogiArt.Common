// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>One row of <c>app_link_shared_section</c>: what the source shares of one section. The app's own values are elsewhere.</summary>
public class AppLinkSharedSection
{
    [MaxLength(AppLinkLimits.SectionNameLength)]
    public string Section { get; set; } = string.Empty;

    public AppLinkSharedSectionState State { get; set; }

    public byte[]? Content { get; set; }

    [MaxLength(AppLinkLimits.HashLength)]
    public string? Tag { get; set; }
}
