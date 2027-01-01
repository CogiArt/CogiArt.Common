// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Finds the given names in a text: the whole name, longest first, and each of its words but the small ones ("von", "de"). Case and
/// accents do not matter, but a word alone counts only with a capital where the name has one or is very short. An abbreviation in a
/// name ("Dr.") is no word of it. A genitive s stays outside, and digits written onto a name belong to it.
/// </summary>
internal sealed class LlmMaskNames
{
    private const char GenitiveEnding = 's';
    private const char AbbreviationPoint = '.';

    private readonly Dictionary<string, bool> _needsCapital = new(StringComparer.Ordinal);
    private readonly HashSet<string> _firstWords = new(StringComparer.Ordinal);

    /// <param name="names">The given names; of one that is no phrase (<see cref="IsPhrase"/>) only the words are looked for here</param>
    internal LlmMaskNames(IReadOnlyList<string> names)
    {
        foreach (var name in names.Where(IsPhrase))
        {
            var words = LlmMaskWords.Split(name);
            var needsCapital = words.Count == 1 && (char.IsUpper(name[0]) || name.Length < LlmMaskDefaults.MinimumFreeCaseLetters);
            for (var mode = 0; mode < LlmMaskWords.FoldModeCount; mode++)
            {
                _needsCapital[LlmMaskWords.Key(name, words, 0, words.Count, mode)!] = needsCapital;
                _firstWords.Add(LlmMaskWords.Fold(words[0].Value, mode));
            }
        }

        foreach (var (_, word, _) in WordsOf(names))
        {
            for (var mode = 0; mode < LlmMaskWords.FoldModeCount; mode++)
            {
                var key = LlmMaskWords.Fold(word, mode);
                _needsCapital.TryAdd(key, true);
                _firstWords.Add(key);
            }
        }
    }

    /// <summary>True for a name of one to four words with at least two letters; any other is looked for as it is written.</summary>
    internal static bool IsPhrase(string value)
    {
        var words = LlmMaskWords.Split(value);
        return words.Count is > 0 and <= LlmMaskDefaults.MaxNameWords
            && words[0].Index == 0
            && words[^1].Index + words[^1].Length == value.Length
            && value.Count(char.IsLetter) >= LlmMaskDefaults.MinimumNameLetters
            && LlmMaskWords.Key(value, words, 0, words.Count, 0) is not null;
    }

    /// <summary>The words of names of several words that are masked on their own.</summary>
    internal static IEnumerable<(string Name, string Word, int Place)> WordsOf(IEnumerable<string> names) =>
        from name in names
        let words = LlmMaskWords.Split(name)
        where words.Count > 1
        from place in Enumerable.Range(0, Math.Min(words.Count, LlmMaskDefaults.LastWordLetter - LlmMaskDefaults.FirstWordLetter + 1))
        let word = words[place].Value
        let end = words[place].Index + word.Length
        where char.IsUpper(word[0]) && (end == name.Length || name[end] != AbbreviationPoint)
            && word.Length >= LlmMaskDefaults.MinimumNameLetters && !LlmMaskDefaults.SmallNameWords.Contains(word)
        select (name, word, place);

    /// <param name="text">The text to look through</param>
    /// <param name="covered">The characters another value already takes</param>
    internal IEnumerable<LlmMaskMatch> Find(string text, bool[] covered)
    {
        if (_needsCapital.Count == 0)
        {
            yield break;
        }

        var words = LlmMaskWords.Split(text);
        for (var index = 0; index < words.Count; index++)
        {
            if (Longest(text, words, index, covered) is not var (count, ending))
            {
                continue;
            }

            var last = words[index + count - 1];
            var start = words[index].Index;
            var end = last.Index + last.Length - ending;
            while (start > 0 && !covered[start - 1] && char.IsDigit(text[start - 1]))
            {
                start--;
            }

            while (ending == 0 && end < text.Length && !covered[end] && char.IsLetterOrDigit(text[end]))
            {
                end++;
            }

            yield return new LlmMaskMatch(LlmMaskKind.Name, start, end - start);
            index += count - 1;
        }
    }

    private (int Count, int Ending)? Longest(string text, IReadOnlyList<Match> words, int index, bool[] covered)
    {
        var word = words[index].Value;
        var isCapital = char.IsUpper(word[0]);
        for (var mode = 0; mode < LlmMaskWords.FoldModeCount; mode++)
        {
            if (!_firstWords.Contains(LlmMaskWords.Fold(word, mode)))
            {
                continue;
            }

            for (var count = Math.Min(LlmMaskDefaults.MaxNameWords, words.Count - index); count > 0; count--)
            {
                if (!Enumerable.Range(index, count).Any(place => covered[words[place].Index])
                    && LlmMaskWords.Key(text, words, index, count, mode) is { } key
                    && Counts(key, isCapital))
                {
                    return (count, 0);
                }
            }
        }

        return word.Length > LlmMaskDefaults.MinimumNameLetters
            && char.ToLowerInvariant(word[^1]) == GenitiveEnding
            && !covered[words[index].Index]
            && Enumerable.Range(0, LlmMaskWords.FoldModeCount).Any(mode => Counts(LlmMaskWords.Fold(word[..^1], mode), isCapital))
                ? (1, 1)
                : null;
    }

    private bool Counts(string key, bool isCapital) => _needsCapital.TryGetValue(key, out var needsCapital) && (isCapital || !needsCapital);
}
