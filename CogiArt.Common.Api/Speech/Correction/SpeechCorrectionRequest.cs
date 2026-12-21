// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>
/// One call of the AI correction. <see cref="ToString"/> names the type only, so the text never reaches a log by accident.
/// </summary>
/// <param name="SystemText">The fixed system text</param>
/// <param name="Message">The language, the terms and the (masked) transcript, one per line</param>
/// <param name="Temperature">The sampling temperature</param>
/// <param name="MaxOutputTokens">The most output tokens (<see cref="SpeechOutputTokenCap"/>)</param>
public sealed record SpeechCorrectionRequest(string SystemText, string Message, double Temperature, int MaxOutputTokens)
{
    public override string ToString() => nameof(SpeechCorrectionRequest);
}
