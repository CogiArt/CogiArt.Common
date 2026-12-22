// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns a provider of the wire into the provider the page works with: an API that does not send apiVersion gives null, one
 * that does not send priority gives the default priority, one that does not send keyUnreadable gives a readable key (false).
 * @param wire - The provider as the API listed it
 */
import { LlmLimits } from './llm-limits.constants';
import { LlmProvider } from './llm-provider.interface';
import { LlmProviderWire } from './llm-provider-wire.interface';

export function normalizeProvider(wire: LlmProviderWire): LlmProvider {
  return {
    ...wire,
    apiVersion: wire.apiVersion ?? null,
    priority: wire.priority ?? LlmLimits.PRIORITY_DEFAULT,
    keyUnreadable: wire.keyUnreadable ?? false,
    isShared: wire.isShared === true,
  };
}
