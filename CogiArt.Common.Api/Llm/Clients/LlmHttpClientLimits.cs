// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// The time and size limits of the named LLM clients and how long a pooled connection is reused.
/// </summary>
public static class LlmHttpClientLimits
{
    public const int LlmTimeoutMinutes = 5;
    public const int SyncTimeoutSeconds = 30;
    public const int SyncMaxAnswerBytes = 4 * 1024 * 1024;
    public const int DiscoveryTimeoutSeconds = 5;
    public const int DiscoveryMaxAnswerBytes = 64 * 1024;
    public const int PooledConnectionMinutes = 2;
}