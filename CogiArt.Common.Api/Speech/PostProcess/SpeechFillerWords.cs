// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Stt;

namespace CogiArt.Common.Api.Speech.PostProcess;

/// <summary>
/// The filler words the merged post-processing may drop, per language of speech input: German takes the fillers of the cleanup guard
/// (<see cref="SpeechCleanupWords.Fillers"/>); the other lists hold only sounds that are never a word of their language ("er" is a
/// filler in English, but a pronoun in German, so it is listed for English only). A language without a list has no fillers.
/// </summary>
public static class SpeechFillerWords
{
    private static readonly FrozenSet<string> None = FrozenSet<string>.Empty;

    private static readonly FrozenDictionary<string, FrozenSet<string>> ByLanguage = new Dictionary<string, FrozenSet<string>>(StringComparer.Ordinal)
    {
        [SpeechRules.German] = SpeechCleanupWords.Fillers,
        ["en"] = new[] { "uh", "uhm", "um", "umm", "erm", "er", "hm", "hmm", "mhm", "mm" }.ToFrozenSet(StringComparer.Ordinal),
        ["fr"] = new[] { "euh", "heu", "hum", "hm", "hmm", "mmh" }.ToFrozenSet(StringComparer.Ordinal),
        ["it"] = new[] { "ehm", "uhm", "mmm", "hmm", "hm", "ehh" }.ToFrozenSet(StringComparer.Ordinal),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <param name="language">The language of the speech (de, en, fr or it)</param>
    public static FrozenSet<string> For(string language) => ByLanguage.GetValueOrDefault(language) ?? None;
}
