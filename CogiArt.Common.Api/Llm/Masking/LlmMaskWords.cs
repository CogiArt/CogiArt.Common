// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Splits a text into name words and folds them, so a given name and the same name in a text have one key. A word is letters, joined
/// inside by an apostrophe; an English 's stays outside. White space, one hyphen or one comma joins two words of a name, and a hyphen
/// counts like white space. Folding
/// ignores case and accents and has two forms for umlauts: ü as ue and ü as u.
/// </summary>
internal static partial class LlmMaskWords
{
    internal const int FoldModeCount = 2;

    private const char Comma = ',';
    private const char Space = ' ';
    private const char Hyphen = '-';
    private const char CurlyApostrophe = '’';
    private const char StraightApostrophe = '\'';

    internal static IReadOnlyList<Match> Split(string text) => WordPattern().Matches(text);

    /// <summary>The words again, but those a hyphen joins are one: where each such group starts and how many words it has.</summary>
    internal static IReadOnlyList<(int First, int Count)> Groups(string text, IReadOnlyList<Match> words)
    {
        var groups = new List<(int First, int Count)>();
        for (var i = 0; i < words.Count; i++)
        {
            if (i > 0 && IsHyphen(text, words[i - 1], words[i]))
            {
                groups[^1] = (groups[^1].First, groups[^1].Count + 1);
            }
            else
            {
                groups.Add((i, 1));
            }
        }

        return groups;
    }

    /// <summary>The folded key of some words in a row; null when what stands between them does not allow one name.</summary>
    internal static string? Key(string text, IReadOnlyList<Match> words, int first, int count, int mode)
    {
        var builder = new StringBuilder();
        for (var i = first; i < first + count; i++)
        {
            if (i > first)
            {
                var gap = text[(words[i - 1].Index + words[i - 1].Length)..words[i].Index].Trim();
                var isComma = gap.Length == 1 && gap[0] == Comma;
                if (gap.Length > 0 && !isComma && !IsHyphen(text, words[i - 1], words[i]))
                {
                    return null;
                }

                builder.Append(isComma ? Comma : Space);
            }

            builder.Append(Fold(words[i].Value, mode));
        }

        return builder.ToString();
    }

    internal static string Fold(string word, int mode)
    {
        var lower = word.Normalize(NormalizationForm.FormC).ToLowerInvariant().Replace("ß", "ss", StringComparison.Ordinal);
        if (mode == 0)
        {
            lower = lower
                .Replace("ä", "ae", StringComparison.Ordinal)
                .Replace("ö", "oe", StringComparison.Ordinal)
                .Replace("ü", "ue", StringComparison.Ordinal);
        }

        var builder = new StringBuilder(lower.Length);
        foreach (var character in lower.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character == CurlyApostrophe ? StraightApostrophe : character);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static bool IsHyphen(string text, Match left, Match right)
    {
        var end = left.Index + left.Length;
        return right.Index == end + 1 && text[end] == Hyphen;
    }

    [GeneratedRegex(@"[\p{L}\p{M}]+(?:['’](?![sS](?![\p{L}\p{M}]))[\p{L}\p{M}]+)*", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();
}
