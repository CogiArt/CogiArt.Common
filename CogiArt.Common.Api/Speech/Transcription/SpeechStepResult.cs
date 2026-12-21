// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// The result of one post-processing step.
/// </summary>
/// <param name="Text">The changed text with <see cref="SpeechStepOutcome.Changed"/>; null otherwise</param>
/// <param name="Outcome">What came of the step</param>
/// <param name="ModelId">The model the step asked; null when it asked none</param>
public sealed record SpeechStepResult(string? Text, SpeechStepOutcome Outcome, string? ModelId = null)
{
    public static SpeechStepResult Skipped { get; } = new(null, SpeechStepOutcome.Skipped);

    public static SpeechStepResult TimedOut { get; } = new(null, SpeechStepOutcome.TimedOut);

    public static SpeechStepResult Failed { get; } = new(null, SpeechStepOutcome.Failed);

    public override string ToString() => nameof(SpeechStepResult) + " " + Outcome;
}
