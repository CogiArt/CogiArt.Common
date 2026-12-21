// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.Speech.Stt;

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// The answer of a successful transcription.
/// </summary>
/// <param name="Text">The recognised text, cleaned of control characters and cut to <see cref="SpeechRules.MaxTextLength"/></param>
/// <param name="BeforeCleanup">The text before the local cleanup, cleaned the same way, when the cleanup changed it; null otherwise
/// (the input bar offers it to put back); left out of the JSON when null</param>
/// <param name="Correction">What came of the cleanup and the AI correction, one of <see cref="SpeechCorrectionOutcomes"/>, so the
/// input bar can mark a text that stayed uncorrected</param>
public sealed record SpeechTranscription(
    string Text,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? BeforeCleanup,
    string Correction);
