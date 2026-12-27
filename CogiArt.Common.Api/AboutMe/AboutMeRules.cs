// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.Core.Text;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// The one check of a value, applied where it is written and again where it is received: cleaned, within the length of its field,
/// and a home town that names a place only (no digit, comma or at sign, in any width).
/// </summary>
public static class AboutMeRules
{
    public const string Informal = "informal";
    public const string Formal = "formal";

    private const char IdeographicComma = '\u3001';
    private const char ArabicComma = '\u060C';

    /// <returns>The value to keep, empty to delete it; null when it breaks the rule of the field</returns>
    public static string? Clean(AboutMeField field, string? value)
    {
        var cleaned = field == AboutMeField.Notes
            ? TextSanitizer.Clean(TextSanitizer.RemoveFormatCharacters(value), int.MaxValue - 1, allowLineBreaks: true).Trim()
            : TextSanitizer.CleanName(value, int.MaxValue - 1);
        if (cleaned.Length == 0)
        {
            return string.Empty;
        }

        if (cleaned.Length > AboutMeFields.MaxLength(field))
        {
            return null;
        }

        return field switch
        {
            AboutMeField.AddressForm => cleaned is Informal or Formal ? cleaned : null,
            AboutMeField.HomeTown => IsPlaceOnly(cleaned) ? cleaned : null,
            _ => cleaned,
        };
    }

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
