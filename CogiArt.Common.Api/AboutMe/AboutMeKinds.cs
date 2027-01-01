// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// What is fixed about each kind: its key, its section on a link, its longest value and whether the owner may have several.
/// Pastimes and subjects are one field: <see cref="AboutMeKind.Interest"/> only names rows an earlier version wrote, which are read
/// as <see cref="AboutMeKind.Hobby"/>. Its section stays known but gives nothing.
/// </summary>
public static class AboutMeKinds
{
    public const int MaxRowsPerKind = 20;

    /// <summary>Room for the rows of both earlier fields.</summary>
    public const int MaxHobbyRows = 2 * MaxRowsPerKind;

    public const int MaxLabelLength = 20;

    /// <summary>Stands between the label and the value where a row has a label; a label holds no colon.</summary>
    public const string LabelSeparator = ": ";

    private const string SectionPrefix = "me-";

    private static readonly IReadOnlyDictionary<AboutMeKind, (string Key, string Section, int MaxLength, bool Multiple)> Known =
        new Dictionary<AboutMeKind, (string, string, int, bool)>
        {
            [AboutMeKind.CallName] = ("callName", "call-name", 40, false),
            [AboutMeKind.AddressForm] = ("addressForm", "address-form", 8, false),
            [AboutMeKind.Gender] = ("gender", "gender", 8, false),
            [AboutMeKind.BirthYear] = ("birthYear", "birth-year", 4, false),
            [AboutMeKind.HomeTown] = ("homeTown", "home-town", 60, false),
            [AboutMeKind.Occupation] = ("occupation", "occupation", 120, false),
            [AboutMeKind.MaritalStatus] = ("maritalStatus", "marital-status", 11, false),
            [AboutMeKind.Child] = ("child", "child", 7, true),
            [AboutMeKind.Hobby] = ("hobby", "hobby", 120, true),
            [AboutMeKind.Interest] = ("interest", "interest", 60, true),
            [AboutMeKind.Other] = ("other", "other", 200, false),
            [AboutMeKind.Street] = ("street", "street", 120, false),
            [AboutMeKind.PostalCode] = ("postalCode", "postal-code", 12, false),
            [AboutMeKind.Country] = ("country", "country", 60, false),
            [AboutMeKind.Phone] = ("phone", "phone", 40, true),
            [AboutMeKind.WorkPlace] = ("workPlace", "work-place", 60, false),
            [AboutMeKind.FirstName] = ("firstName", "first-name", 60, false),
            [AboutMeKind.LastName] = ("lastName", "last-name", 60, false),
        };

    public static IReadOnlyList<AboutMeKind> All { get; } = Enum.GetValues<AboutMeKind>();

    /// <summary>The kinds the owner sees and writes.</summary>
    public static IReadOnlyList<AboutMeKind> Shown { get; } = All.Where(kind => kind != AboutMeKind.Interest).ToList();

    public static string Key(AboutMeKind kind) => Known[kind].Key;

    public static string Section(AboutMeKind kind) => SectionPrefix + Known[kind].Section;

    public static int MaxLength(AboutMeKind kind) => Known[kind].MaxLength;

    public static bool Multiple(AboutMeKind kind) => Known[kind].Multiple;

    public static int MaxRows(AboutMeKind kind) => kind == AboutMeKind.Hobby ? MaxHobbyRows : MaxRowsPerKind;

    /// <returns>Whether a row of the kind carries a short label of the owner's choice</returns>
    public static bool Labelled(AboutMeKind kind) => kind == AboutMeKind.Phone;

    /// <returns>Null for a key that names no kind, also one a newer version wrote</returns>
    public static AboutMeKind? Parse(string? key) =>
        All.Where(kind => string.Equals(Key(kind), key, StringComparison.Ordinal)).Cast<AboutMeKind?>().FirstOrDefault();

    /// <returns>Whether the section carries one of these kinds; such a section needs the right of the profile section</returns>
    public static bool IsSection(string section) => section.StartsWith(SectionPrefix, StringComparison.Ordinal);
}
