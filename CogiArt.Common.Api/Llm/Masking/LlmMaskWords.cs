// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Splits a text into name words and folds them, so a given name and the same name in a text have one key. A word is letters, joined
/// inside by an apostrophe or hyphen; an English 's stays outside. Only white space or one comma joins two words of a name. Folding
/// ignores case and accents and has two forms for umlauts: ü as ue and ü as u.
/// </summary>
internal static partial class LlmMaskWords
{
    internal const int FoldModeCount = 2;

    private const char Comma = ',';
    private const char Space = ' ';
    private const char CurlyApostrophe = '’';
    private const char StraightApostrophe = '\'';

    internal static IReadOnlyList<Match> Split(string text) => WordPattern().Matches(text);

    /// <summary>The folded key of some words in a row; null when what stands between them does not allow one name.</summary>
    internal static string? Key(string text, IReadOnlyList<Match> words, int first, int count, int mode)
    {
        var builder = new StringBuilder();
        for (var i = first; i < first + count; i++)
        {
            if (i > first)
            {
                var gap = text[(words[i - 1].Index + words[i - 1].Length)..words[i].Index].Trim();
                if (gap.Length > 1 || (gap.Length == 1 && gap[0] != Comma))
                {
                    return null;
                }

                builder.Append(gap.Length == 1 ? Comma : Space);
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

    [GeneratedRegex(@"[\p{L}\p{M}]+(?:['’\-](?![sS](?![\p{L}\p{M}]))[\p{L}\p{M}]+)*", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();
}
