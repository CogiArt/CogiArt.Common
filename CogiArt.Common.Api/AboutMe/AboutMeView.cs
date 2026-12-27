// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>Every kind, filled or not.</summary>
public sealed class AboutMeView
{
    public required IReadOnlyList<AboutMeKindView> Kinds { get; init; }

    /// <summary>When a fact was last kept or deleted; null when never.</summary>
    public DateTime? ChangedUtc { get; init; }
}
