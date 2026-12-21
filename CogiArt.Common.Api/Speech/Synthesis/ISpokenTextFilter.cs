// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Synthesis;

/// <summary>
/// The app's last word on what the voice may read: for example a pseudonymising app replaces every token still in the text by a
/// withheld word of the language. <see cref="SpokenTextPreparer"/> calls it twice, after the markdown is out and as its very last
/// step. The default (<see cref="NoSpokenTextFilter"/>) changes nothing. Must never log the text.
/// </summary>
public interface ISpokenTextFilter
{
    /// <param name="text">The sentence as prepared so far</param>
    /// <param name="language">The language of the voice, one of <see cref="Stt.SpeechRules.Languages"/></param>
    /// <returns>The text the voice may read</returns>
    string Filter(string text, string language);
}
