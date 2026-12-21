// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// The eight providers the first start stores. Qwen Cloud is preset with its Token Plan address; a pay-as-you-go key needs the
/// pay-as-you-go address, entered by the user. Groq (OpenAI-compatible, since 2026-12-18) uses the address of its catalog entry.
/// Ollama runs on this machine and needs no key.
/// </summary>
public static class LlmProviderPresets
{
    private const string DefaultApiVersion = "v1";
    private const string AnthropicApiVersion = "2023-06-01";

    public static IReadOnlyList<LlmProviderPreset> All { get; } =
    [
        new(LlmProviderIds.OpenAi, "OpenAI", "https://api.openai.com/v1/", DefaultApiVersion, true),
        new(LlmProviderIds.Anthropic, "Anthropic", "https://api.anthropic.com/v1/", AnthropicApiVersion, true),
        new(LlmProviderIds.Google, "Google Gemini", "https://generativelanguage.googleapis.com/v1/", DefaultApiVersion, true),
        new(LlmProviderIds.Mistral, "Mistral AI", "https://api.mistral.ai/v1/", DefaultApiVersion, true),
        new(LlmProviderIds.DeepSeek, "DeepSeek", "https://api.deepseek.com/v1/", DefaultApiVersion, true),
        new(LlmProviderIds.Qwen, "Qwen Cloud", KnownLlmProviderCatalog.QwenCloudEndpoint, DefaultApiVersion, true),
        new(LlmProviderIds.Groq, "Groq", KnownLlmProviderCatalog.GroqEndpoint, DefaultApiVersion, true),
        new(LlmProviderIds.Ollama, "Ollama (local)", "http://localhost:11434/v1/", DefaultApiVersion, false),
    ];

    /// <summary>The address a preset is seeded with; null when the id names no preset.</summary>
    /// <param name="providerId">The id of a provider</param>
    public static string? PresetBaseUrl(string providerId) =>
        All.Where(preset => string.Equals(preset.ProviderId, providerId, StringComparison.Ordinal))
            .Select(preset => preset.BaseUrl)
            .FirstOrDefault();
}