// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The identity the hidden user name field carries next to a provider key field, so a password manager never connects the key with
 * the sign-in password of the app: the fixed text "api-key:" and the provider id. Display only, never put into a request.
 * @param providerId - The id of the AI provider
 */
const API_KEY_IDENTITY_PREFIX = 'api-key:';

export function apiKeyIdentity(providerId: string): string {
  return `${API_KEY_IDENTITY_PREFIX}${providerId}`;
}
