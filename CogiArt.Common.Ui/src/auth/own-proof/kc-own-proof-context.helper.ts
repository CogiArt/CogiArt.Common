// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The context of a request that may ask for an own proof: what the dialog then names.
 * @param action - One of KC_OWN_PROOF_ACTIONS
 * @param target - What the action is about: the freely chosen name, and the host of its address shown on its own
 * @param lines - Further translation keys
 */
import { HttpContext } from '@angular/common/http';
import { KcOwnProofAction } from './kc-own-proof-action.interface';
import { KC_OWN_PROOF_ACTION } from './kc-own-proof-action.token';
import { KcOwnProofTarget } from './kc-own-proof-target.interface';

export function ownProofContext(action: KcOwnProofAction, target: string | KcOwnProofTarget = '', lines: readonly string[] = []): HttpContext {
  const named = typeof target === 'string' ? { target } : target;
  return new HttpContext().set(KC_OWN_PROOF_ACTION, { ...action, ...named, lines });
}

export function ownProofTarget(name: string, address: string | null | undefined): KcOwnProofTarget {
  const host = address ? (URL.canParse(address) ? new URL(address).host : address) : '';
  return { target: name, host };
}
