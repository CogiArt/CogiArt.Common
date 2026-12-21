// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Stt;

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// The demo's stand-in for smoothing: it drops every word that is a filler in one of the languages of speech input
/// (<see cref="SpeechFillerWords"/>), with the punctuation glued to it, and keeps every other word as it is.
/// </summary>
public static class DemoFillers
{
    private const char WordSeparator = ' ';
    private static readonly char[] Punctuation = [',', '.', ';', ':', '!', '?'];

    private static readonly HashSet<string> All =
        SpeechRules.Languages.SelectMany(SpeechFillerWords.For).ToHashSet(StringComparer.Ordinal);

    /// <param name="text">The transcript</param>
    public static string Drop(string text) =>
        string.Join(
            WordSeparator,
            text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Where(word => !All.Contains(word.Trim(Punctuation).ToLowerInvariant())));
}
