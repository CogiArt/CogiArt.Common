// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>One row of <c>owner_about_me_app</c>: which app a connection was made for, as the source noted it when it was made.</summary>
public class AboutMeAppMark
{
    public Guid LinkId { get; set; }

    public string AppKind { get; set; } = string.Empty;
}
