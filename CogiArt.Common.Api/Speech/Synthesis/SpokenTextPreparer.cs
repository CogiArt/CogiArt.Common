// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Core.Text;

namespace CogiArt.Common.Api.Speech.Synthesis;

/// <summary>
/// Makes one sentence of an answer ready for the voice: markdown out (<see cref="TtsTextSanitizer"/>), the markers a sentence cut left
/// unpaired out, the app's filter (<see cref="ISpokenTextFilter"/>, for example pseudonym tokens replaced by a withheld word), format
/// characters out (<see cref="TextSanitizer.RemoveFormatCharacters"/>), trimmed, and the app's filter once more as the very last
/// step, so no cleaning step can leave or create what the filter removes. The length is not checked here: the route checks the input,
/// the synthesis the prepared text.
/// </summary>
/// <param name="filter">The app's spoken-text filter; changes nothing by default</param>
public sealed partial class SpokenTextPreparer(ISpokenTextFilter filter)
{
    /// <param name="raw">One sentence as the page shows it</param>
    /// <param name="language">The language of the voice</param>
    /// <returns>The text to speak; null when nothing speakable is left</returns>
    public string? Prepare(string raw, string language)
    {
        var text = TtsTextSanitizer.Sanitize(raw);
        text = StrayMarker().Replace(text, string.Empty);
        text = filter.Filter(text, language);
        text = TextSanitizer.RemoveFormatCharacters(text).Trim();
        text = filter.Filter(text, language).Trim();
        return text.Length == 0 ? null : text;
    }

    [GeneratedRegex(@"`+|(?<![\p{L}\p{N}])__+|__+(?![\p{L}\p{N}])|^[ \t]*\*+[ \t]*$|^[ \t]*(?:#{2,}[ \t]*|#[ \t]*$)", RegexOptions.Multiline)]
    private static partial Regex StrayMarker();
}
