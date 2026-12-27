// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>The facts an app may use. No record, so no text form ever holds a value.</summary>
/// <param name="values">The kinds that have values</param>
public sealed class AboutMeDetails(IReadOnlyDictionary<AboutMeKind, IReadOnlyList<string>> values)
{
    public static AboutMeDetails Empty { get; } = new(new Dictionary<AboutMeKind, IReadOnlyList<string>>());

    /// <returns>Null when the kind has no value or was not asked for</returns>
    public string? Of(AboutMeKind kind) => AllOf(kind) is [var first, ..] ? first : null;

    public IReadOnlyList<string> AllOf(AboutMeKind kind) => values.GetValueOrDefault(kind) ?? [];

    public override string ToString() => "[about me]";
}
