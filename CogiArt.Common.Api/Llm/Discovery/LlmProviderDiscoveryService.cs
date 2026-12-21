// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;

namespace CogiArt.Common.Api.Llm.Discovery;

/// <summary>
/// Proposes the catalogue providers (<see cref="KnownLlmProviderCatalog"/>) whose id and endpoint are both not stored yet: an id is
/// compared without regard to letter case, an endpoint after trimming, without regard to letter case and with a trailing slash.
/// Every candidate is probed once, all at the same time, without any key. Without the web search flag nothing else happens and the
/// answer says the web search is not available. With it, the app's <see cref="ILlmProviderWebSearch"/> runs first while no other
/// search or model update runs (<see cref="ILlmModelSyncGate"/>; null when one does), and its candidates follow the catalogue
/// candidates, probed like them; the catalogue candidates are answered whatever became of the search. A candidate is never stored.
/// By default the library refuses no destination; the opt-in outbound address guard (<c>OutboundAddressGuard</c>) or the app's client
/// customizer may keep private addresses out.
/// </summary>
/// <param name="repository">Reads the stored providers</param>
/// <param name="probe">Checks whether an endpoint answers</param>
/// <param name="providerWebSearch">The app's web search, or the default that offers none</param>
/// <param name="gate">Lets one web search or model update run at a time</param>
public sealed class LlmProviderDiscoveryService(
    ILlmSettingsRepository repository,
    ConnectivityProbeLlmProviderClient probe,
    ILlmProviderWebSearch providerWebSearch,
    ILlmModelSyncGate gate)
{
    /// <param name="webSearch">True also asks the app's web search</param>
    /// <returns>The candidates, or null when a web search was asked for while a model update or another search runs</returns>
    public async Task<LlmProviderDiscovery?> DiscoverAsync(bool webSearch, CancellationToken cancellationToken)
    {
        using var lease = webSearch ? gate.TryEnter() : null;
        if (webSearch && lease is null)
        {
            return null;
        }

        var stored = await repository.ListProvidersAsync(cancellationToken);
        var knownIds = stored.Select(provider => provider.ProviderId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownUrls = stored
            .Where(provider => !string.IsNullOrWhiteSpace(provider.BaseUrl))
            .Select(provider => ProviderEndpointComparison.Comparable(provider.BaseUrl!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var open = KnownLlmProviderCatalog.Entries
            .Where(entry => !knownIds.Contains(entry.ProviderId) && !knownUrls.Contains(ProviderEndpointComparison.Comparable(entry.BaseUrl)))
            .Select(entry => new LlmProviderCandidate(
                entry.ProviderId, entry.ProviderName, entry.BaseUrl, entry.ApiVersion, entry.RequiresApiKey, entry.DocsUrl,
                ProviderCandidateSource.Catalog, ProviderConnectivity.Unknown))
            .ToList();
        var search = webSearch ? await providerWebSearch.SearchAsync(open, cancellationToken) : null;
        var web = search?.Candidates ?? [];
        var all = open.Concat(web.Select(candidate => candidate with { Source = ProviderCandidateSource.Web })).ToList();
        var probes = await Task.WhenAll(all.Select(candidate => probe.ProbeAsync(candidate.BaseUrl, cancellationToken)));

        var candidates = all.Select((candidate, index) => candidate with { Connectivity = probes[index] }).ToList();
        return new LlmProviderDiscovery(search?.Availability ?? WebSearchAvailability.NotAvailable, candidates, search?.TokensCharged);
    }
}
