// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech.Cloud;

/// <summary>
/// The cloud recognition models the owner can choose, one per provider, checked against the providers' documentation on 2026-12-16.
/// The stored id does not name the provider's model, so a model the provider retires is replaced here without touching the database.
/// OpenAI takes several languages in a field of its own name for this model; the others take one.
/// </summary>
public static class CloudSpeechModels
{
    public const string OpenAiProviderId = "openai";
    public const string MistralProviderId = "mistral";
    public const string GroqProviderId = "groq";
    private const string LanguageField = "language";
    private const string LanguagesField = "languages[]";

    public static IReadOnlyList<CloudSpeechModel> All { get; } =
    [
        new(SpeechModelIds.CloudOpenAi, OpenAiProviderId, "OpenAI", "gpt-transcribe", LanguagesField),
        new(SpeechModelIds.CloudMistral, MistralProviderId, "Mistral", "voxtral-mini-transcribe-3", LanguageField),
        new(SpeechModelIds.CloudGroq, GroqProviderId, "Groq", "whisper-large-v3", LanguageField),
    ];

    /// <param name="id">The id of the choice</param>
    public static CloudSpeechModel? Find(string id) => All.FirstOrDefault(model => string.Equals(model.Id, id, StringComparison.Ordinal));
}
