// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// The named HTTP clients of the LLM area: model calls, model update, provider discovery and cloud speech recognition.
/// </summary>
public static class LlmHttpClientNames
{
    public const string Llm = "llm";
    public const string Sync = "llm-sync";
    public const string Discovery = "llm-discovery";
    public const string CloudStt = "cloud-stt";

    /// <summary>The clients whose addresses the owner enters, guarded when the outbound address guard is on.</summary>
    public static IReadOnlyList<string> Guarded { get; } = [Llm, Sync, Discovery, CloudStt];
}