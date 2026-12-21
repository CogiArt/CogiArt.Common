// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>
/// The answer of one call of the AI correction. <see cref="ToString"/> names the type only, so the text never reaches a log by accident.
/// </summary>
/// <param name="Success">True when the model answered</param>
/// <param name="Content">The restored content; null without one</param>
/// <param name="Truncated">True when the answer was cut off at the output limit</param>
/// <param name="ReasoningOnly">True when the model gave only thinking and no content</param>
/// <param name="InputTokens">The input tokens the provider reported; 0 when it reported none</param>
/// <param name="OutputTokens">The output tokens the provider reported (thinking included); 0 when it reported none</param>
public sealed record SpeechCorrectionAnswer(
    bool Success, string? Content, bool Truncated, bool ReasoningOnly, int InputTokens, int OutputTokens)
{
    public override string ToString() => nameof(SpeechCorrectionAnswer);
}
