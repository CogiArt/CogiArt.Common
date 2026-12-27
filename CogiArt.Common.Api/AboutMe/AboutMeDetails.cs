// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>The details an app may use. No record, so no text form ever holds a value.</summary>
/// <param name="values">The fields that have a value</param>
public sealed class AboutMeDetails(IReadOnlyDictionary<AboutMeField, string> values)
{
    public static AboutMeDetails Empty { get; } = new(new Dictionary<AboutMeField, string>());

    /// <returns>Null when the field has no value or was not asked for</returns>
    public string? Of(AboutMeField field) => values.GetValueOrDefault(field);

    public override string ToString() => "[about me]";
}
