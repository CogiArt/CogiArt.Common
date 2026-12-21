// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Usage;

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>
/// The most output tokens of a correction or cleanup call: a corrected transcript is about as long as the transcript, so the cap is
/// twice its estimated tokens plus <see cref="OutputTokenSlack"/>, never more than the fixed cap of the step. A short transcript thus
/// cannot make a model write (and charge) a long answer.
/// </summary>
public static class SpeechOutputTokenCap
{
    public const int OutputTokensPerInputToken = 2;
    public const int OutputTokenSlack = 32;

    /// <param name="fixedCap">The fixed cap of the step</param>
    /// <param name="transcript">The text that is sent</param>
    public static int For(int fixedCap, string transcript) =>
        Math.Min(fixedCap, (UsageEstimate.Tokens(transcript.Length) * OutputTokensPerInputToken) + OutputTokenSlack);
}
