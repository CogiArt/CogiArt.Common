// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Speech.Stt;

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// Keeps Cyrillic and Greek letters out of a text spoken in a language written in Latin script: the recognition model detects
/// the language itself and can write a short word in another script. A word the model is known to write that way becomes the
/// word of the spoken language, every other foreign letter is written with Latin letters by its sound. Latin letters are never
/// changed, and a language that is not listed as written in Latin script is left as it is.
/// </summary>
public static partial class LatinScriptSpeechRule
{
    private const char CyrillicAndGreekFirst = '\u0370';
    private const char CyrillicAndGreekLast = '\u052F';
    private const char GreekExtendedFirst = '\u1F00';
    private const char GreekExtendedLast = '\u1FFF';

    private static readonly HashSet<string> LatinScriptLanguages = new(StringComparer.Ordinal) { SpeechRules.German, "en", "fr", "it" };

    private static readonly Dictionary<string, Dictionary<string, string>> KnownWords = new(StringComparer.Ordinal)
    {
        [SpeechRules.German] = new(StringComparer.OrdinalIgnoreCase) { ["я"] = "ja", ["стоп"] = "stopp" },
    };

    private static readonly Dictionary<char, string> LatinLetters = new()
    {
        ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['ґ'] = "g", ['д'] = "d", ['ђ'] = "dj", ['ѓ'] = "gj", ['е'] = "e",
        ['ё'] = "yo", ['є'] = "ye", ['ж'] = "zh", ['з'] = "z", ['ѕ'] = "dz", ['и'] = "i", ['і'] = "i", ['ї'] = "yi", ['й'] = "y",
        ['ј'] = "j", ['к'] = "k", ['ќ'] = "kj", ['л'] = "l", ['љ'] = "lj", ['м'] = "m", ['н'] = "n", ['њ'] = "nj", ['о'] = "o",
        ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t", ['ћ'] = "c", ['у'] = "u", ['ў'] = "u", ['ф'] = "f", ['х'] = "kh",
        ['ц'] = "ts", ['ч'] = "ch", ['џ'] = "dz", ['ш'] = "sh", ['щ'] = "shch", ['ъ'] = "", ['ы'] = "y", ['ь'] = "",
        ['э'] = "e", ['ю'] = "yu", ['я'] = "ya",
        ['α'] = "a", ['β'] = "v", ['γ'] = "g", ['δ'] = "d", ['ε'] = "e", ['ζ'] = "z", ['η'] = "i", ['θ'] = "th", ['ι'] = "i",
        ['κ'] = "k", ['λ'] = "l", ['μ'] = "m", ['ν'] = "n", ['ξ'] = "x", ['ο'] = "o", ['π'] = "p", ['ρ'] = "r", ['σ'] = "s",
        ['ς'] = "s", ['τ'] = "t", ['υ'] = "u", ['φ'] = "f", ['χ'] = "ch", ['ψ'] = "ps", ['ω'] = "o",
    };

    /// <param name="text">The recognised text</param>
    /// <param name="language">The language code the speaker asked for</param>
    public static string Apply(string text, string language) =>
        LatinScriptLanguages.Contains(language) && text.Any(IsForeignLetter)
            ? Word().Replace(text, match => Rewrite(match.Value, language))
            : text;

    private static string Rewrite(string word, string language)
    {
        if (!word.Any(IsForeignLetter))
        {
            return word;
        }

        if (KnownWords.TryGetValue(language, out var words) && words.TryGetValue(word, out var known))
        {
            return WithCaseOf(word[0], known);
        }

        var written = new StringBuilder();
        var afterForeign = false;
        foreach (var character in word)
        {
            if (IsForeignLetter(character))
            {
                written.Append(WithCaseOf(character, Transliterate(character)));
                afterForeign = true;
            }
            else if (!afterForeign || !IsAccent(character))
            {
                written.Append(character);
                afterForeign = false;
            }
        }

        return written.ToString();
    }

    private static string Transliterate(char letter)
    {
        if (LatinLetters.TryGetValue(char.ToLowerInvariant(letter), out var latin))
        {
            return latin;
        }

        var parts = letter.ToString().Normalize(NormalizationForm.FormKD)
            .Select(part => LatinLetters.GetValueOrDefault(char.ToLowerInvariant(part)));
        return string.Concat(parts);
    }

    private static string WithCaseOf(char source, string latin) =>
        char.IsUpper(source) && latin.Length > 0 ? char.ToUpperInvariant(latin[0]) + latin[1..] : latin;

    private static bool IsForeignLetter(char character) =>
        character is >= CyrillicAndGreekFirst and <= CyrillicAndGreekLast or >= GreekExtendedFirst and <= GreekExtendedLast
        && char.IsLetter(character);

    private static bool IsAccent(char character) => char.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark;

    [GeneratedRegex(@"\p{L}[\p{L}\p{M}]*")]
    private static partial Regex Word();
}
