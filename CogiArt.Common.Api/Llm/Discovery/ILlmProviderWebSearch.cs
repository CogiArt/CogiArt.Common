// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Discovery;

/// <summary>
/// The app's web search for providers that are neither stored nor in the catalogue (budget-bound, with its own client policy). The
/// discovery asks it only when the owner asked for a web search, and only while no model update runs.
/// </summary>
public interface ILlmProviderWebSearch
{
    /// <param name="known">The catalogue candidates the discovery proposes already (not probed yet); the search leaves these and the
    /// stored providers out</param>
    Task<LlmProviderWebSearchResult> SearchAsync(IReadOnlyCollection<LlmProviderCandidate> known, CancellationToken cancellationToken);
}
