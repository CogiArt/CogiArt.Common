// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// The values of <c>correction</c> in the answer of a transcription. <see cref="Corrected"/>: the cleanup or the AI correction looked
/// at the text (whether or not it changed it); <see cref="UncorrectedTimeout"/>: a step ran out of the time of the post-processing, or
/// too little was left for it; <see cref="UncorrectedError"/>: a step failed or its answer was refused; <see cref="Skipped"/>: nothing
/// was asked for, or no step could run (no model, no cleanup service, another language, a text too long, no budget). Every value but
/// <see cref="Corrected"/> leaves the text after the name list.
/// </summary>
public static class SpeechCorrectionOutcomes
{
    public const string Corrected = "corrected";
    public const string UncorrectedTimeout = "uncorrected-timeout";
    public const string UncorrectedError = "uncorrected-error";
    public const string Skipped = "skipped";
}
