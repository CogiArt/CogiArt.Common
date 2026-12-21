// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech.Synthesis;

/// <summary>
/// The wire contract of the voice of the local speech service (Klacks.Stt): the route of a speech request and its fields (no model,
/// no speed: the route has no model field and nothing global to change), the id of the voice model in the list of models, the error
/// code of a missing model and how much of an error body is read. The models route and its members are those of speech input
/// (<see cref="Stt.LocalSttContract"/>).
/// </summary>
internal static class LocalTtsContract
{
    internal const string SpeechRoute = "v1/audio/speech";
    internal const string InputField = "input";
    internal const string VoiceField = "voice";
    internal const string LanguageField = "language";
    internal const string ModelId = SpeechModelIds.Voice;
    internal const string ModelNotInstalledCode = "model_not_installed";
    internal const string ErrorProperty = "error";
    internal const string CodeProperty = "code";
    internal const int MaxErrorBodyBytes = 1024;
}
