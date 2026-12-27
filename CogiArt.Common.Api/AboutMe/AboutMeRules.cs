// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using CogiArt.Common.Api.Core.Text;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// The one check of a value, applied where it is written and again where it is received: cleaned, within the length of its kind,
/// one of the fixed words or a year where the kind asks for that, and a home town that names a place only (no digit, comma or at
/// sign, in any width).
/// </summary>
public static class AboutMeRules
{
    public const string Informal = "informal";
    public const string Formal = "formal";

    /// <summary>A child whose year of birth is not given.</summary>
    public const string YearUnknown = "unknown";

    public const int EarliestYear = 1900;

    private const int YearDigits = 4;
    private const int MinPhoneDigits = 3;
    private const string PhoneSigns = " +-()/.";
    private const char IdeographicComma = '\u3001';
    private const char ArabicComma = '\u060C';

    private static readonly IReadOnlyList<string> AddressForms = [Informal, Formal];

    private static readonly IReadOnlyList<string> Genders = ["female", "male", "diverse"];

    private static readonly IReadOnlyList<string> MaritalStates =
        ["single", "married", "partnership", "separated", "divorced", "widowed"];

    /// <param name="latestYear">The current year, where the value is written</param>
    /// <returns>The value to keep, empty to delete it; null when it breaks the rule of the kind</returns>
    public static string? Clean(AboutMeKind kind, string? value, int latestYear = int.MaxValue)
    {
        var cleaned = TextSanitizer.CleanName(value, int.MaxValue - 1);
        if (cleaned.Length == 0)
        {
            return string.Empty;
        }

        if (cleaned.Length > AboutMeKinds.MaxLength(kind))
        {
            return null;
        }

        return kind switch
        {
            AboutMeKind.AddressForm => AddressForms.Contains(cleaned) ? cleaned : null,
            AboutMeKind.Gender => Genders.Contains(cleaned) ? cleaned : null,
            AboutMeKind.MaritalStatus => MaritalStates.Contains(cleaned) ? cleaned : null,
            AboutMeKind.BirthYear => IsYear(cleaned, latestYear) ? cleaned : null,
            AboutMeKind.Child => cleaned == YearUnknown || IsYear(cleaned, latestYear) ? cleaned : null,
            AboutMeKind.HomeTown or AboutMeKind.Country or AboutMeKind.WorkPlace => IsPlaceOnly(cleaned) ? cleaned : null,
            AboutMeKind.PostalCode => IsPostalCode(cleaned) ? cleaned : null,
            AboutMeKind.Phone => IsPhoneNumber(cleaned) ? cleaned : null,
            _ => cleaned,
        };
    }

    /// <returns>The cleaned label, empty for none; null when the kind has no label or it does not fit</returns>
    public static string? CleanLabel(AboutMeKind kind, string? label)
    {
        var cleaned = TextSanitizer.CleanName(label, int.MaxValue - 1);
        if (cleaned.Length == 0)
        {
            return string.Empty;
        }

        return AboutMeKinds.Labelled(kind) && cleaned.Length <= AboutMeKinds.MaxLabelLength && !cleaned.Contains(':')
            ? cleaned
            : null;
    }

    private static bool IsPostalCode(string text) => text.All(sign => char.IsAsciiLetterOrDigit(sign) || sign is ' ' or '-');

    private static bool IsPhoneNumber(string text) =>
        text.All(sign => char.IsAsciiDigit(sign) || PhoneSigns.Contains(sign)) && text.Count(char.IsAsciiDigit) >= MinPhoneDigits;

    private static bool IsYear(string text, int latestYear) =>
        text.Length == YearDigits && text.All(char.IsAsciiDigit)
        && int.Parse(text, CultureInfo.InvariantCulture) is var year && year >= EarliestYear && year <= latestYear;

    private static bool IsPlaceOnly(string town)
    {
        foreach (var rune in town.Normalize(NormalizationForm.FormKC).EnumerateRunes())
        {
            if (Rune.IsDigit(rune) || rune.Value is ',' or '@' or IdeographicComma or ArabicComma)
            {
                return false;
            }
        }

        return true;
    }
}
