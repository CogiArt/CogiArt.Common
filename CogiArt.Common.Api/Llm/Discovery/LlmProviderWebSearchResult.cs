// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Discovery;

/// <summary>
/// What the app's web search found.
/// </summary>
/// <param name="Availability">What became of the search</param>
/// <param name="Candidates">Providers not known yet; the library probes them and sets their connectivity</param>
/// <param name="TokensCharged">Tokens the search charged, or null</param>
public sealed record LlmProviderWebSearchResult(
    WebSearchAvailability Availability, IReadOnlyList<LlmProviderCandidate> Candidates, int? TokensCharged);
