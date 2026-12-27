// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>One fact as the owner's page shows it.</summary>
public sealed class AboutMeRowView
{
    public required string Id { get; init; }

    public required string Value { get; init; }

    public required string Label { get; init; }

    public required string Origin { get; init; }

    public required DateTime ChangedUtc { get; init; }
}
