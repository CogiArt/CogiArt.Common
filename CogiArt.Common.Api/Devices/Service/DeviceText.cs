// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using CogiArt.Common.Api.Core.Text;

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// The rule for the one-line texts of the Devices area (a device name, a label): trimmed, at most the column length, no control character
/// (Unicode Cc) and no format character (Unicode Cf: bidirectional overrides, zero-width characters), so a list never shows a name that
/// reads differently from what it is.
/// </summary>
public static class DeviceText
{
    /// <param name="raw">The text as sent</param>
    /// <param name="maxLength">The column length</param>
    /// <returns>The trimmed text; null when it is empty, too long or holds a refused character</returns>
    public static string? CleanLine(string? raw, int maxLength)
    {
        var trimmed = raw?.Trim() ?? string.Empty;
        return trimmed.Length is 0 || trimmed.Length > maxLength
            || TextSanitizer.Clean(trimmed, maxLength, allowLineBreaks: false) != trimmed
            || trimmed.EnumerateRunes().Any(rune => Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format)
            ? null
            : trimmed;
    }
}
