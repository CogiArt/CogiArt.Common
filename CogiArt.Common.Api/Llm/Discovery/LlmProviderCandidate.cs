// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Discovery;

/// <summary>
/// A provider the discovery proposes; it is never stored by the discovery.
/// </summary>
public sealed record LlmProviderCandidate(
    string ProviderId,
    string ProviderName,
    string BaseUrl,
    string? ApiVersion,
    bool RequiresApiKey,
    string? DocsUrl,
    ProviderCandidateSource Source,
    ProviderConnectivity Connectivity);
