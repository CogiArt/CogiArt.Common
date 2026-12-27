// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Speech.Stt;

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// Gives a one-word German answer back its German word: the recognition model detects the language itself and writes a single short
/// "Ja" mostly as "Yeah". Only a text that is nothing but this one word changes, never a word inside a sentence.
/// </summary>
public static partial class ShortAnswerRule
{
    private static readonly Dictionary<string, string> GermanAnswers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Yeah"] = "Ja",
        ["Yep"] = "Ja",
        ["Nine"] = "Nein",
        ["Good"] = "Gut",
        ["Hello"] = "Hallo",
    };

    /// <param name="text">The recognised text</param>
    /// <param name="language">The language code the speaker asked for</param>
    public static string Apply(string text, string language)
    {
        var answer = SingleWord().Match(text);
        return language == SpeechRules.German && answer.Success && GermanAnswers.TryGetValue(answer.Groups["word"].Value, out var german)
            ? german + answer.Groups["end"].Value
            : text;
    }

    [GeneratedRegex(@"^\s*(?<word>\p{L}+)(?<end>[.!?]?)\s*$")]
    private static partial Regex SingleWord();
}
