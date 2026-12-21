// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Model for deserializing one OpenAI-compatible streaming response chunk.
/// </summary>

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Llm.Clients.Shared;

public class OpenAIStreamChunk
{
    [JsonPropertyName("choices")]
    public List<OpenAIStreamChoice> Choices { get; set; } = new();

    [JsonPropertyName("usage")]
    public OpenAIUsageResponse? Usage { get; set; }
}
