// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>One kind with its rows as the owner's page shows it.</summary>
public sealed class AboutMeKindView
{
    public required string Key { get; init; }

    public required bool Multiple { get; init; }

    public required int MaxLength { get; init; }

    public required bool Labelled { get; init; }

    /// <summary>Whether every connected app gets it, whatever the list says.</summary>
    public required bool EveryApp { get; init; }

    /// <summary>The apps this kind is handed to.</summary>
    public required IReadOnlyList<string> Recipients { get; init; }

    public required IReadOnlyList<AboutMeRowView> Rows { get; init; }
}
