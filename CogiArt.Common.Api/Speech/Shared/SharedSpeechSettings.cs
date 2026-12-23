// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech.Shared;

/// <summary>
/// The content of the speech section: what the owner set at the source. The microphone and the address of a local speech service
/// belong to the device and never travel.
/// </summary>
public sealed record SharedSpeechSettings(
    SpeechEngine Engine,
    bool SpokenReplies,
    string ReplyVoice,
    bool AiCorrection,
    bool Cleanup,
    string RecognitionModel,
    int? PauseMs);
