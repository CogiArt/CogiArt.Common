// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>What is fixed about each field: its key in the owner's routes, its section on a link and its longest value.</summary>
public static class AboutMeFields
{
    private const string SectionPrefix = "me-";

    private static readonly IReadOnlyDictionary<AboutMeField, (string Key, string Section, int MaxLength)> Known =
        new Dictionary<AboutMeField, (string, string, int)>
        {
            [AboutMeField.AddressForm] = ("addressForm", "address-form", 8),
            [AboutMeField.CallName] = ("callName", "call-name", 40),
            [AboutMeField.Salutation] = ("salutation", "salutation", 40),
            [AboutMeField.Occupation] = ("occupation", "occupation", 120),
            [AboutMeField.HomeTown] = ("homeTown", "home-town", 60),
            [AboutMeField.Interests] = ("interests", "interests", 300),
            [AboutMeField.Notes] = ("notes", "notes", 1000),
        };

    public static IReadOnlyList<AboutMeField> All { get; } = Enum.GetValues<AboutMeField>();

    public static string Key(AboutMeField field) => Known[field].Key;

    public static string Section(AboutMeField field) => SectionPrefix + Known[field].Section;

    public static int MaxLength(AboutMeField field) => Known[field].MaxLength;

    /// <returns>Null for a key that names no field</returns>
    public static AboutMeField? Parse(string? key) =>
        All.Where(field => string.Equals(Key(field), key, StringComparison.Ordinal)).Cast<AboutMeField?>().FirstOrDefault();

    /// <returns>Whether the section carries one of these fields; such a section needs the right of the profile section</returns>
    public static bool IsSection(string section) => section.StartsWith(SectionPrefix, StringComparison.Ordinal);
}
