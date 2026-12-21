// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// What came of one post-processing step (the local cleanup or the AI correction): it changed the text, accepted it as it is, did not
/// run, ran out of time, or failed (an error, or an answer that was refused).
/// </summary>
public enum SpeechStepOutcome
{
    Changed,
    Unchanged,
    Skipped,
    TimedOut,
    Failed,
}
