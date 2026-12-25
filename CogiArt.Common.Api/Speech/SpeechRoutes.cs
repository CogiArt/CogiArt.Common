// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech;

/// <summary>
/// The routes of the speech area, the same the Klacks web UIs already call.
/// </summary>
public static class SpeechRoutes
{
    public const string Settings = "api/speech/settings";
    public const string CloudConsent = Settings + "/cloud-consent";
    public const string Status = "api/speech/status";
    public const string Transcribe = "api/speech/transcribe";
    public const string Glossary = "api/speech/glossary";
    public const string GlossaryEntry = Glossary + "/{id:guid}";
    public const string Synthesize = "api/speech/synthesize";
    public const string ModelsInstall = "api/speech/models/install";
    public const string Voice = "api/speech/voice";
    public const string SpokenReplies = Voice + "/spoken-replies";
}
