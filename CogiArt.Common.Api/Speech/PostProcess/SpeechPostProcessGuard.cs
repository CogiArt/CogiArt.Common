// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Stt;

namespace CogiArt.Common.Api.Speech.PostProcess;

/// <summary>
/// Decides whether the answer of the merged post-processing may replace the recognised text. It is accepted when one of three rules
/// takes it: the correction guard on the two texts as they are (<see cref="SpeechCorrectionGuard"/>); the same guard after the filler
/// words of the language (<see cref="SpeechFillerWords"/>) were taken out of both texts, so dropping "äh" before a "nicht" or in "ähm
/// ja" is free; and, for German speech, the cleanup guard (<see cref="SpeechCleanupGuard"/>, repetitions and self-corrections) with the
/// terms that were sent. Every rule keeps the invariants of the correction guard or the cleanup guard: a negation or a number is never
/// dropped, added or changed, and an answer that moved too far (an answer to the transcript, an added sentence) is refused.
/// </summary>
public static class SpeechPostProcessGuard
{
    private const char WordSeparator = ' ';

    private static readonly char[] Punctuation = [',', '.', ';', ':', '!', '?', '…', '-', '–'];

    /// <param name="recognised">The text after the name list</param>
    /// <param name="answer">The cleaned answer of the model</param>
    /// <param name="language">The language of the speech (de, en, fr or it)</param>
    /// <param name="terms">The terms of the name list that were sent</param>
    public static bool Accept(string recognised, string answer, string language, IReadOnlyList<string> terms)
    {
        if (string.IsNullOrWhiteSpace(answer))
        {
            return false;
        }

        if (SpeechCorrectionGuard.Accept(recognised, answer))
        {
            return true;
        }

        var fillers = SpeechFillerWords.For(language);
        var withoutFillers = WithoutFillers(recognised, fillers);
        if (withoutFillers.Length > 0 && SpeechCorrectionGuard.Accept(withoutFillers, WithoutFillers(answer, fillers)))
        {
            return true;
        }

        return string.Equals(language, SpeechRules.German, StringComparison.Ordinal)
            && SpeechCleanupGuard.Judge(recognised, answer, terms).Accepted;
    }

    private static string WithoutFillers(string text, IReadOnlySet<string> fillers) =>
        string.Join(
            WordSeparator,
            text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Where(word => !fillers.Contains(word.Trim(Punctuation).ToLowerInvariant())));
}
