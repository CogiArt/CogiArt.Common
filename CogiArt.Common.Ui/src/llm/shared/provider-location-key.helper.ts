// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the sentence that says where a provider is, from its stored address: on the computer running the app, on
 * another computer of a private network, anywhere else (also for an address that cannot be read, so nothing is claimed to stay
 * inside), or no address.
 * @param provider - One provider as the API lists it
 */
import { LlmProvider } from './llm-provider.interface';
import { isLocalNetworkAddress, isThisComputer } from './provider-address.helper';

const NONE_KEY = 'ai-settings.provider.address-none';
export const PROVIDER_LOCAL_KEY = 'ai-settings.provider.location-local';
const LOCAL_KEY = PROVIDER_LOCAL_KEY;
const NETWORK_KEY = 'ai-settings.provider.location-network';
const OUTSIDE_KEY = 'ai-settings.provider.location-outside';

export function providerLocationKey(provider: LlmProvider): string {
  const address = (provider.baseUrl ?? '').trim();
  if (address === '') return NONE_KEY;
  if (!isLocalNetworkAddress(address)) return OUTSIDE_KEY;
  return isThisComputer(new URL(address).hostname) ? LOCAL_KEY : NETWORK_KEY;
}
