// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Synthesis;

/// <summary>
/// What the library accepts for spoken replies and how it talks to the voice of the local speech service. One request speaks one
/// sentence of at most <see cref="MaxTextChars"/> characters (the size of the service's own chunks), checked on the text as sent; the
/// prepared text (folded characters can multiply, a replaced token of the app's filter can be longer than the token) is checked once
/// more against <see cref="MaxPreparedChars"/>; the body is at most <see cref="MaxBodyBytes"/>. The answer is read up to
/// <see cref="MaxAudioBytes"/>; the service gets <see cref="SynthesizeTimeoutSeconds"/> to speak. The models check uses the limits of
/// speech input (<see cref="Stt.SpeechRules.ModelsTimeoutSeconds"/>, <see cref="Stt.SpeechRules.MaxModelsAnswerBytes"/>).
/// </summary>
public static class SpeechSynthesisRules
{
    public const int MaxTextChars = 400;
    public const int MaxPreparedChars = 800;
    public const int MaxBodyBytes = 4 * 1024;
    public const int MaxAudioBytes = 4 * 1024 * 1024;
    public const int SynthesizeTimeoutSeconds = 45;
}
