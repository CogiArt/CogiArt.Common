// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>One field as the owner's page shows it.</summary>
public sealed class AboutMeFieldView
{
    public required string Key { get; init; }

    public required int MaxLength { get; init; }

    public required string Value { get; init; }
}
