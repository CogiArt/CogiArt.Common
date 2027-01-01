// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Finds the values that need no list, by their shape: web addresses (with a scheme or www, or a host with a path), mail addresses,
/// IBANs and card numbers (checksum checked), Swiss AHV numbers, phone numbers (starting with + or 0, at least nine digits), postal
/// addresses (<see cref="LlmMaskAddressPatterns"/>) and digit runs of eight or more that are no calendar date. The earlier rule in the
/// order of <see cref="Find"/> wins. Dates, amounts, times and short numbers stay.
/// </summary>
internal static partial class LlmMaskPatterns
{
    private const string UrlTrailingPunctuation = ".,;:!?";
    private const string AhvSeparator = ".";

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
        FindIbans(text, matches, covered);
        FindAhvNumbers(text, matches, covered);
        FindCards(text, matches, covered);
        FindPhones(text, matches, covered);
        FindReferences(text, matches, covered);
        foreach (var address in LlmMaskAddressPatterns.Find(text))
        {
            TryAdd(matches, covered, address);
        }

        matches.Sort((left, right) => left.Index.CompareTo(right.Index));
        return matches;
    }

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

    private static void FindIbans(string text, List<LlmMaskMatch> matches, bool[] covered)
    {
        foreach (Match candidate in IbanCandidatePattern().Matches(text))
        {
            for (var end = candidate.Length; end > 0; end--)
            {
                if (!char.IsAsciiLetterOrDigit(candidate.Value[end - 1]))
                {
                    continue;
                }

                var next = candidate.Index + end;
                if (next < text.Length && char.IsLetterOrDigit(text[next]))
                {
                    continue;
                }

                if (LlmMaskChecksums.IsValidIban(candidate.Value[..end].Replace(" ", string.Empty, StringComparison.Ordinal)))
                {
                    TryAdd(matches, covered, new LlmMaskMatch(LlmMaskKind.Iban, candidate.Index, end));
                    break;
                }
            }
        }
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

    private static void FindCards(string text, List<LlmMaskMatch> matches, bool[] covered)
    {
        foreach (Match candidate in CardPattern().Matches(text))
        {
            var digits = Digits(candidate.Value);
            if (digits.Length >= LlmMaskDefaults.MinimumCardDigits && digits.Length <= LlmMaskDefaults.MaximumCardDigits
                && LlmMaskChecksums.IsValidLuhn(digits))
            {
                TryAdd(matches, covered, new LlmMaskMatch(LlmMaskKind.Reference, candidate.Index, candidate.Length));
            }
        }
    }

    private static void FindPhones(string text, List<LlmMaskMatch> matches, bool[] covered)
    {
        foreach (Match candidate in PhoneCandidatePattern().Matches(text))
        {
            if (IsPhone(candidate.Value))
            {
                TryAdd(matches, covered, new LlmMaskMatch(LlmMaskKind.Phone, candidate.Index, candidate.Length));
            }
        }
    }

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

    private static bool IsPhone(string value)
    {
        var digits = Digits(value);
        return (value.StartsWith('+') || value.StartsWith('0'))
            && digits.Length >= LlmMaskDefaults.MinimumPhoneDigits
            && !DatePattern().IsMatch(value);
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

    [GeneratedRegex(@"(?<![\p{L}\p{N}@])(?<scheme>https?://|www\.)[^\s<>""'\])}\\\p{Cc}]{1,2000}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"(?<![\p{L}\p{N}@._%+\-/:])(?<host>(?:[\p{L}\p{N}](?:[\p{L}\p{N}\-]{0,61}[\p{L}\p{N}])?\.)+\p{L}{2,24})/[^\s<>""'\])}\\\p{Cc}]{1,2000}", RegexOptions.CultureInvariant)]
    private static partial Regex BareUrlPattern();

    [GeneratedRegex(@"(?<![\w.%+\-])[\p{L}\p{N}._%+\-]{1,64}@[\p{L}\p{N}\-]{1,63}(?:\.[\p{L}\p{N}\-]{1,63}){0,3}\.\p{L}{2,24}(?![\w\-])", RegexOptions.CultureInvariant)]
    private static partial Regex MailPattern();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])[A-Za-z]{2}\d{2}(?: ?[A-Za-z0-9]){11,30}", RegexOptions.CultureInvariant)]
    private static partial Regex IbanCandidatePattern();

    [GeneratedRegex(@"(?<![\d.])756(?<separator>[. \-]?)\d{4}\k<separator>\d{4}\k<separator>\d{2}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex AhvPattern();

    [GeneratedRegex(@"(?<!\d)\d{4}(?:[ \-]\d{3,6}){2,3}(?:[ \-]\d{1,4})?(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex CardPattern();

    [GeneratedRegex(@"(?<![\w+\-./@])(?<!\d:)(?<!::)\+?\d[\d \-()/]{5,30}\d(?![\w\-@:/])", RegexOptions.CultureInvariant)]
    private static partial Regex PhoneCandidatePattern();

    [GeneratedRegex(@"(?<!\d)\d{1,2}[/\-]\d{1,2}[/\-]\d{2,4}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"(?<!\d)\d{8,}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex DigitRunPattern();
}
