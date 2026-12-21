// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Stt;

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>
/// The English names of the languages of speech input, for the language line of the correction prompt.
/// </summary>
public static class SpeechLanguageNames
{
    public static IReadOnlyDictionary<string, string> All { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [SpeechRules.German] = "German",
        ["en"] = "English",
        ["fr"] = "French",
        ["it"] = "Italian",
    };
}
