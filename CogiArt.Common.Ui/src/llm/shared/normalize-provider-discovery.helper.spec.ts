// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { normalizeProviderDiscovery } from './normalize-provider-discovery.helper';

describe('normalizeProviderDiscovery', () => {
  it('reads the answer of the API: the web search state and the candidates, catalogue first', () => {
    const discovery = normalizeProviderDiscovery({
      webSearch: 'Done',
      candidates: [
        { providerId: 'openai', providerName: 'OpenAI', baseUrl: 'https://api.openai.com/v1/', apiVersion: null, requiresApiKey: true, docsUrl: null, source: 'Catalog', connectivity: 'ReachableNeedsKey' },
        { providerId: 'web-ai', providerName: 'Web AI', baseUrl: 'https://web.example/v1/', apiVersion: null, requiresApiKey: true, docsUrl: 'https://web.example/docs', source: 'Web', connectivity: 'Reachable' },
      ],
      webSearchTokensCharged: 120,
    });

    expect(discovery.webSearch).toBe('Done');
    expect(discovery.candidates.map((candidate) => [candidate.providerId, candidate.source, candidate.connectivity])).toEqual([
      ['openai', 'catalog', 'ReachableNeedsKey'],
      ['web-ai', 'web', 'Reachable'],
    ]);
  });

  it('gives an empty list and NotAvailable for an empty body or missing fields', () => {
    expect(normalizeProviderDiscovery(null)).toEqual({ webSearch: 'NotAvailable', candidates: [] });
    expect(normalizeProviderDiscovery({})).toEqual({ webSearch: 'NotAvailable', candidates: [] });
  });

  it('takes a web search state it does not know as Failed', () => {
    expect(normalizeProviderDiscovery({ webSearch: 'SomethingNew' }).webSearch).toBe('Failed');
  });
});
