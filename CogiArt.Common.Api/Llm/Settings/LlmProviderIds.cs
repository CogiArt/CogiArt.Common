// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// The ids of the preset providers; the id also picks the provider client (see the provider factory).
/// </summary>
public static class LlmProviderIds
{
    public const string OpenAi = "openai";
    public const string Anthropic = "anthropic";
    public const string Google = "google";
    public const string Mistral = "mistral";
    public const string DeepSeek = "deepseek";
    public const string Qwen = "qwen";
    public const string Groq = "groq";
    public const string Ollama = "ollama";
}