// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The words for a right the other app reports for the token (information only): "unmasked" and "masked" of an app that shows
 * messages, "own-orders" and "all-orders" of an app that writes drafts. Any other value has no words and is shown as it came.
 * @param scope - The right as the other app names it
 */
const SCOPE_KEYS: Readonly<Record<string, string>> = {
  masked: 'mcp-client.scope.masked',
  unmasked: 'mcp-client.scope.unmasked',
  'own-orders': 'mcp-client.scope.own-orders',
  'all-orders': 'mcp-client.scope.all-orders',
};

export function mcpClientScopeKey(scope: string): string | null {
  return Object.hasOwn(SCOPE_KEYS, scope) ? SCOPE_KEYS[scope] : null;
}
