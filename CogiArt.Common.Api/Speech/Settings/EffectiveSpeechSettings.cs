// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Settings;

/// <summary>
/// The speech settings that apply now: the stored row, or the defaults when nothing is stored.
/// </summary>
/// <param name="Engine">The engine for speech input; <c>None</c> switches speech off</param>
/// <param name="SpokenReplies">Whether answers are read aloud</param>
/// <param name="ReplyVoice">The voice that reads them</param>
/// <param name="SpokenRepliesChosen">Whether the switch for spoken replies was ever set, not only taken by default</param>
/// <param name="AiCorrection">Whether the recognised text of the assistant bar goes to the default model for a correction</param>
/// <param name="Cleanup">Whether the recognised German text of the assistant bar goes to the local cleanup service</param>
/// <param name="RecognitionModel">The model that turns speech into text, one of <see cref="SpeechModelIds.RecognitionChoices"/></param>
public sealed record EffectiveSpeechSettings(
    SpeechEngine Engine,
    bool SpokenReplies,
    string ReplyVoice,
    bool AiCorrection = true,
    bool Cleanup = false,
    string RecognitionModel = SpeechModelIds.Recognition,
    bool SpokenRepliesChosen = false);
