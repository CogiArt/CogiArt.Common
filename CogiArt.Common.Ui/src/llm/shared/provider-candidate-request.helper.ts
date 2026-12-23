// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the body of the creation of a discovered provider with the fields of the candidate as they are: switched off, with
 * the default priority and without a key; one that needs no key at a local address is switched on (a candidate has none; the owner enters it later).
 * @param candidate - The candidate the owner chose
 */
import { LlmLimits } from './llm-limits.constants';
import { AddLlmProviderRequest } from './add-llm-provider-request.interface';
import { ProviderCandidate } from './provider-candidate.interface';
import { isLocalNetworkAddress } from './provider-address.helper';
import { providerAddRequest } from './provider-add-request.helper';

export function providerCandidateRequest(candidate: ProviderCandidate): AddLlmProviderRequest {
  return providerAddRequest({
    providerId: candidate.providerId,
    providerName: candidate.providerName,
    apiKey: '',
    requiresApiKey: candidate.requiresApiKey,
    baseUrl: candidate.baseUrl,
    apiVersion: candidate.apiVersion ?? '',
    isEnabled: !candidate.requiresApiKey && isLocalNetworkAddress(candidate.baseUrl),
    priority: LlmLimits.PRIORITY_DEFAULT,
  });
}
