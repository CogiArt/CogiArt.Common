// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells why the default model cannot write notes, as an i18n key with the names it needs, or null when it can. Mirrors the
 * rule of the API (LlmProviderReadiness, LlmProviderEndpointRule), checked in this order: no model at all (then there is
 * nothing to choose; with a card that takes the settings over from another app, the reason names that card), no default model, the default
 * model is off, its provider is missing, off, needs a key that is not stored, stores a key the API can no longer read (another key
 * ring), has no address, or has an address the API
 * does not allow (only https; plain http only to the computer running the app, or to another one when no key is needed and none is
 * stored, or also with a key when the app allows it; never with a user name in the address). An address that cannot be read
 * here gives no warning, because a wrong warning is worse than a missing one; for the same reason the address is not judged
 * while the app's switch is not known yet (null). providerCanAnswer: the same rule for one provider (switched on, key stored
 * when one is needed, address allowed as far as it can be judged), key stored when one is needed and readable by the API), used for the models a task may be given.
 * @param providers - The AI providers as the API lists them
 * @param models - The configured models as the API lists them
 * @param allowKeyOverPlainHttp - The app lets a key go over plain http to another computer (GET api/llm/administration); null
 *   while unknown
 * @param provider - One provider as the API lists it
 * @param sourceCardTitleKey - i18n key of the title of the page's card that takes settings over from another app; null without one
 */
import { DefaultModelProblem } from './default-model-problem.interface';
import { LlmModel } from './llm-model.interface';
import { LlmProvider } from './llm-provider.interface';
import { HTTP, HTTPS, isThisComputer } from './provider-address.helper';

const REASON_KEYS = {
  noModel: 'ai-settings.readiness.no-model',
  noModelSourceCard: 'ai-settings.readiness.no-model-source-card',
  noDefault: 'ai-settings.readiness.no-default',
  modelOff: 'ai-settings.readiness.model-off',
  providerMissing: 'ai-settings.readiness.provider-missing',
  providerOff: 'ai-settings.readiness.provider-off',
  keyMissing: 'ai-settings.readiness.key-missing',
  keyUnreadable: 'ai-settings.readiness.key-unreadable',
  addressMissing: 'ai-settings.readiness.address-missing',
  addressNotAllowed: 'ai-settings.readiness.address-not-allowed',
  addressNotAllowedPlainHttp: 'ai-settings.readiness.address-not-allowed-plain-http',
} as const;

const problem = (reasonKey: string, params: Readonly<Record<string, string>> = {}): DefaultModelProblem => ({ reasonKey, params });

const addressAllowed = (provider: LlmProvider, address: URL, allowKeyOverPlainHttp: boolean): boolean => {
  if (address.username !== '' || address.password !== '') return false;
  if (address.protocol === HTTPS) return true;
  const keyless = !provider.requiresApiKey && !provider.hasApiKey;
  return address.protocol === HTTP && (isThisComputer(address.hostname) || allowKeyOverPlainHttp || keyless);
};

const parsed = (address: string): URL | null => {
  try {
    return new URL(address);
  } catch {
    return null;
  }
};

export function defaultModelProblem(
  providers: readonly LlmProvider[],
  models: readonly LlmModel[],
  allowKeyOverPlainHttp: boolean | null = false,
  sourceCardTitleKey: string | null = null,
): DefaultModelProblem | null {
  if (models.length === 0) {
    return sourceCardTitleKey === null
      ? problem(REASON_KEYS.noModel)
      : { ...problem(REASON_KEYS.noModelSourceCard), cardTitleKey: sourceCardTitleKey };
  }
  const model = models.find((candidate) => candidate.isDefault);
  if (model === undefined) return problem(REASON_KEYS.noDefault);
  if (!model.isEnabled) return problem(REASON_KEYS.modelOff, { model: model.modelName });
  const provider = providers.find((candidate) => candidate.providerId === model.providerId);
  if (provider === undefined) return problem(REASON_KEYS.providerMissing, { model: model.modelName });
  const names = { model: model.modelName, provider: provider.providerName };
  if (!provider.isEnabled) return problem(REASON_KEYS.providerOff, names);
  if (provider.requiresApiKey && !provider.hasApiKey) return problem(REASON_KEYS.keyMissing, names);
  if (provider.keyUnreadable) return problem(REASON_KEYS.keyUnreadable, names);
  const address = (provider.baseUrl ?? '').trim();
  if (address === '') return problem(REASON_KEYS.addressMissing, names);
  const url = parsed(address);
  const refused = url !== null && allowKeyOverPlainHttp !== null && !addressAllowed(provider, url, allowKeyOverPlainHttp);
  if (!refused) return null;
  return problem(allowKeyOverPlainHttp ? REASON_KEYS.addressNotAllowedPlainHttp : REASON_KEYS.addressNotAllowed, names);
}

export function providerCanAnswer(provider: LlmProvider, allowKeyOverPlainHttp: boolean | null): boolean {
  if (!provider.isEnabled || (provider.requiresApiKey && !provider.hasApiKey) || provider.keyUnreadable) return false;
  const url = parsed((provider.baseUrl ?? '').trim());
  return url === null || allowKeyOverPlainHttp === null || addressAllowed(provider, url, allowKeyOverPlainHttp);
}
