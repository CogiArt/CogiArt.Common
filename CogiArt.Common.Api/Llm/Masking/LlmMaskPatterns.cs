// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Finds the values that need no list, by their shape: web addresses (with a scheme or www, or a host with a path), mail addresses,
/// IBANs and card numbers (checksum checked), Swiss AHV numbers, phone numbers (starting with + or 0, at least nine digits, grouped by
/// spaces, dots, hyphens, slashes or brackets, no row of times or amounts, and with what looks like a date only behind a country code),
/// postal addresses (<see cref="LlmMaskAddressPatterns"/>) and digit runs of eight or more that are no calendar date. The earlier rule in
/// the order of <see cref="Find"/> wins and a later one sees what is left. A time behind a phone number (8:00, 8h30, 8.00 Uhr, 8.00-12.00) is no part of it. A candidate that is no value uses up nothing: the search goes
/// on with its next character. Dates, amounts, times and short numbers stay.
/// </summary>
internal static partial class LlmMaskPatterns
{
    private const string UrlTrailingPunctuation = ".,;:!?";
    private const string AhvSeparator = ".";
    private const string PhoneGroupSeparators = " -/()";
    private const char Dot = '.';
    private const int LongestTimeChars = 20;
    private const char Taken = '\uFFFC';

    /// <param name="text">The text to look through</param>
    internal static IReadOnlyList<LlmMaskMatch> Find(string text)
    {
        var matches = new List<LlmMaskMatch>();
        if (string.IsNullOrEmpty(text))
        {
            return matches;
        }

        var covered = new bool[text.Length];
        FindUrls(text, matches, covered);
        Collect(MailPattern().Matches(text), LlmMaskKind.Mail, matches, covered);
        FindOverlapping(Left(text, covered), IbanCandidatePattern(), IbanLength, LlmMaskKind.Iban, matches, covered);
        FindAhvNumbers(Left(text, covered), matches, covered);
        FindOverlapping(Left(text, covered), CardPattern(), CardLength, LlmMaskKind.Reference, matches, covered);
        FindPhones(Left(text, covered), matches, covered);
        FindReferences(Left(text, covered), matches, covered);
        foreach (var address in LlmMaskAddressPatterns.Find(Left(text, covered)))
        {
            TryAdd(matches, covered, address);
        }

        matches.Sort((left, right) => left.Index.CompareTo(right.Index));
        return matches;
    }

    private static string Left(string text, bool[] covered) =>
        string.Create(text.Length, (text, covered), static (left, state) =>
        {
            for (var i = 0; i < left.Length; i++)
            {
                left[i] = state.covered[i] ? Taken : state.text[i];
            }
        });

    private static void FindUrls(string text, List<LlmMaskMatch> matches, bool[] covered)
    {
        foreach (Match match in UrlPattern().Matches(text))
        {
            var length = match.Length;
            while (length > 0 && UrlTrailingPunctuation.Contains(text[match.Index + length - 1]))
            {
                length--;
            }

            if (length > match.Groups["scheme"].Length)
            {
                TryAdd(matches, covered, new LlmMaskMatch(LlmMaskKind.Url, match.Index, length));
            }
        }

        foreach (Match match in BareUrlPattern().Matches(text))
        {
            var length = match.Length;
            while (length > 0 && UrlTrailingPunctuation.Contains(text[match.Index + length - 1]))
            {
                length--;
            }

            if (length > match.Groups["host"].Length + 1)
            {
                TryAdd(matches, covered, new LlmMaskMatch(LlmMaskKind.Url, match.Index, length));
            }
        }
    }

    private static void FindOverlapping(
        string text, Regex pattern, Func<string, Match, int> lengthOf, LlmMaskKind kind, List<LlmMaskMatch> matches, bool[] covered)
    {
        var start = 0;
        var end = 0;
        for (var candidate = pattern.Match(text); candidate.Success; candidate = pattern.Match(text, candidate.Index + 1))
        {
            var length = lengthOf(text, candidate);
            if (length == 0)
            {
                continue;
            }

            if (candidate.Index >= end)
            {
                AddStretch(kind, start, end, matches, covered);
                start = candidate.Index;
            }

            end = Math.Max(end, candidate.Index + length);
        }

        AddStretch(kind, start, end, matches, covered);
    }

    private static void AddStretch(LlmMaskKind kind, int start, int end, List<LlmMaskMatch> matches, bool[] covered)
    {
        if (end > start)
        {
            TryAdd(matches, covered, new LlmMaskMatch(kind, start, end - start));
        }
    }

    private static int IbanLength(string text, Match candidate)
    {
        for (var length = candidate.Length; length > 0; length--)
        {
            var next = candidate.Index + length;
            if (char.IsAsciiLetterOrDigit(text[next - 1])
                && (next == text.Length || !char.IsLetterOrDigit(text[next]))
                && LlmMaskChecksums.IsValidIban(candidate.Value[..length].Replace(" ", string.Empty, StringComparison.Ordinal)))
            {
                return length;
            }
        }

        return 0;
    }

    private static void FindAhvNumbers(string text, List<LlmMaskMatch> matches, bool[] covered)
    {
        foreach (Match candidate in AhvPattern().Matches(text))
        {
            if (candidate.Groups["separator"].Value == AhvSeparator || LlmMaskChecksums.IsValidAhv(Digits(candidate.Value)))
            {
                TryAdd(matches, covered, new LlmMaskMatch(LlmMaskKind.Ahv, candidate.Index, candidate.Length));
            }
        }
    }

    private static int CardLength(string text, Match candidate)
    {
        for (var length = candidate.Length; length >= LlmMaskDefaults.MinimumCardDigits; length--)
        {
            var next = candidate.Index + length;
            if (!char.IsAsciiDigit(text[next - 1]) || (next < text.Length && char.IsAsciiDigit(text[next])))
            {
                continue;
            }

            var digits = Digits(candidate.Value[..length]);
            if (digits.Length >= LlmMaskDefaults.MinimumCardDigits && digits.Length <= LlmMaskDefaults.MaximumCardDigits
                && LlmMaskChecksums.IsValidLuhn(digits))
            {
                return length;
            }
        }

        return 0;
    }

    private static void FindPhones(string text, List<LlmMaskMatch> matches, bool[] covered)
    {
        var candidate = PhoneCandidatePattern().Match(text);
        while (candidate.Success)
        {
            var length = PhoneLength(text, candidate, false);
            if (length == 0 && CountryCodePattern().IsMatch(candidate.Value))
            {
                length = PhoneLength(text, candidate, true);
            }

            if (length > 0)
            {
                TryAdd(matches, covered, new LlmMaskMatch(LlmMaskKind.Phone, candidate.Index, length));
            }

            candidate = PhoneCandidatePattern().Match(text, candidate.Index + Math.Max(length, 1));
        }
    }

    private static int PhoneLength(string text, Match candidate, bool mayHoldDate)
    {
        var window = Math.Min(candidate.Length + LongestTimeChars, text.Length - candidate.Index);
        for (var time = TimeBehindPattern().Match(text, candidate.Index, window); time.Success && time.Index < candidate.Index + candidate.Length; time = time.NextMatch())
        {
            var length = PhoneLength(text, candidate, time.Index - candidate.Index, mayHoldDate);
            if (length > 0)
            {
                return length;
            }
        }

        return PhoneLength(text, candidate, candidate.Length, mayHoldDate);
    }

    private static int PhoneLength(string text, Match candidate, int most, bool mayHoldDate)
    {
        for (var length = most; length >= LlmMaskDefaults.MinimumPhoneDigits; length--)
        {
            if (char.IsAsciiDigit(candidate.Value[length - 1]) && EndsPhone(text, candidate.Index + length) && IsPhone(candidate.Value[..length], mayHoldDate))
            {
                return length;
            }
        }

        return 0;
    }

    private static bool EndsPhone(string text, int next) =>
        next == text.Length
        || (!char.IsDigit(text[next]) && !(text[next] == Dot && next + 1 < text.Length && char.IsAsciiDigit(text[next + 1])));

    private static void FindReferences(string text, List<LlmMaskMatch> matches, bool[] covered)
    {
        foreach (Match run in DigitRunPattern().Matches(text))
        {
            if (!IsCompactDate(run.Value))
            {
                TryAdd(matches, covered, new LlmMaskMatch(LlmMaskKind.Reference, run.Index, run.Length));
            }
        }
    }

    private static bool IsPhone(string value, bool mayHoldDate)
    {
        var digits = value.Count(char.IsAsciiDigit);
        return digits >= LlmMaskDefaults.MinimumPhoneDigits
            && (mayHoldDate ? digits <= LlmMaskDefaults.MaximumPhoneDigits : !DatePattern().IsMatch(value))
            && !IsRowOfTimesOrAmounts(value);
    }

    private static bool IsRowOfTimesOrAmounts(string value)
    {
        var groups = value.Split(PhoneGroupSeparators.ToCharArray(), StringSplitOptions.RemoveEmptyEntries);
        var others = groups.Count(group => !TimeOrAmountPattern().IsMatch(group));
        return others < groups.Length && others <= 1 && groups.All(group => !group.Contains(Dot) || TimeOrAmountPattern().IsMatch(group));
    }

    private static bool IsCompactDate(string digits) =>
        digits.Length == LlmMaskDefaults.CompactDateLength
        && DateOnly.TryParseExact(digits, LlmMaskDefaults.CompactDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        && date.Year >= LlmMaskDefaults.CompactDateMinYear && date.Year <= LlmMaskDefaults.CompactDateMaxYear;

    private static string Digits(string value) => new(value.Where(char.IsAsciiDigit).ToArray());

    private static void Collect(MatchCollection found, LlmMaskKind kind, List<LlmMaskMatch> matches, bool[] covered)
    {
        foreach (Match match in found)
        {
            TryAdd(matches, covered, new LlmMaskMatch(kind, match.Index, match.Length));
        }
    }

    private static void TryAdd(List<LlmMaskMatch> matches, bool[] covered, LlmMaskMatch candidate)
    {
        for (var i = candidate.Index; i < candidate.Index + candidate.Length; i++)
        {
            if (covered[i])
            {
                return;
            }
        }

        for (var i = candidate.Index; i < candidate.Index + candidate.Length; i++)
        {
            covered[i] = true;
        }

        matches.Add(candidate);
    }

    [GeneratedRegex(@"(?<![\p{L}\p{N}@])(?<scheme>https?://|www\.)[^\s<>""'\])}\\\p{Cc}]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"(?<![\p{L}\p{N}@._%+\-/:])(?<host>(?:[\p{L}\p{N}](?:[\p{L}\p{N}\-]{0,61}[\p{L}\p{N}])?\.)+\p{L}{2,24})/[^\s<>""'\])}\\\p{Cc}]+", RegexOptions.CultureInvariant)]
    private static partial Regex BareUrlPattern();

    [GeneratedRegex(@"(?<![\w.%+\-])[\p{L}\p{N}._%+\-]{1,64}@[\p{L}\p{N}\-]{1,63}(?:\.[\p{L}\p{N}\-]{1,63}){0,3}\.\p{L}{2,24}(?![\p{L}\p{N}])", RegexOptions.CultureInvariant)]
    private static partial Regex MailPattern();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])[A-Za-z]{2}\d{2}(?: ?[A-Za-z0-9]){11,30}", RegexOptions.CultureInvariant)]
    private static partial Regex IbanCandidatePattern();

    [GeneratedRegex(@"(?<![\d.])756(?<separator>[. \-]?)\d{4}\k<separator>\d{4}\k<separator>\d{2}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex AhvPattern();

    [GeneratedRegex(@"(?<!\d)\d{4}(?:[ \-]\d{3,6}){2,3}(?:[ \-]\d{1,4})?(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex CardPattern();

    [GeneratedRegex(@"(?<![\w+\-./@])(?<!\d:)(?<!::)(?![0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12})[+0]\d[\d .\-()/]{6,80}", RegexOptions.CultureInvariant)]
    private static partial Regex PhoneCandidatePattern();

    [GeneratedRegex(@"(?<=[ \-/(])(?:[01]?\d|2[0-4])(?:[:h][0-5]\d(?!\d|\.\d)|\.[0-5]\d(?=[ ]?(?:Uhr|h|heures|ore|o['’]clock)(?![\p{L}\p{N}])|[ ]?[\-–][ ]?\d{1,2}[.:]\d{2}(?!\d)))", RegexOptions.CultureInvariant)]
    private static partial Regex TimeBehindPattern();

    [GeneratedRegex(@"^(?:\+|00[ ]?[1-9])", RegexOptions.CultureInvariant)]
    private static partial Regex CountryCodePattern();

    [GeneratedRegex(
        @"(?<!\d)(?<!\d[./\-])(?:[0-2]?\d|3[01])(?<separator>[./\-])(?:[0-2]?\d|3[01])\k<separator>(?:\d{4}|\d{2}(?!\k<separator>\d))(?!\d)",
        RegexOptions.CultureInvariant)]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"^\d{1,6}\.\d{1,2}\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex TimeOrAmountPattern();

    [GeneratedRegex(@"(?<!\d)\d{8,}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex DigitRunPattern();
}
