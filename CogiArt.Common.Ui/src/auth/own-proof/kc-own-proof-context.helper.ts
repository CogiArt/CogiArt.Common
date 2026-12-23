// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The context of a request that may ask for an own proof: what the dialog then names.
 * @param action - One of KC_OWN_PROOF_ACTIONS
 * @param target - The name the action is about, shown as text
 * @param lines - Further translation keys
 */
import { HttpContext } from '@angular/common/http';
import { KcOwnProofAction } from './kc-own-proof-action.interface';
import { KC_OWN_PROOF_ACTION } from './kc-own-proof-action.token';

export function ownProofContext(action: KcOwnProofAction, target = '', lines: readonly string[] = []): HttpContext {
  return new HttpContext().set(KC_OWN_PROOF_ACTION, { ...action, target, lines });
}

/** "Name (host)", or whichever of both there is. */
export function ownProofTarget(name: string, address: string | null | undefined): string {
  const host = address ? (URL.canParse(address) ? new URL(address).host : address) : '';
  if (name && host) return `${name} (${host})`;
  return name || host;
}
