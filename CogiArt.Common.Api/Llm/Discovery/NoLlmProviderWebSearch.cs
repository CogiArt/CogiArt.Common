// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Discovery;

/// <summary>
/// The default web search: not available, no candidates.
/// </summary>
public sealed class NoLlmProviderWebSearch : ILlmProviderWebSearch
{
    public Task<LlmProviderWebSearchResult> SearchAsync(IReadOnlyCollection<LlmProviderCandidate> known, CancellationToken cancellationToken) =>
        Task.FromResult(new LlmProviderWebSearchResult(WebSearchAvailability.NotAvailable, [], null));
}
