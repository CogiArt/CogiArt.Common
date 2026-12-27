// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>Every field, filled or not.</summary>
public sealed class AboutMeView
{
    public required IReadOnlyList<AboutMeFieldView> Fields { get; init; }

    /// <summary>When a detail was last kept or deleted; null when never.</summary>
    public DateTime? ChangedUtc { get; init; }
}
