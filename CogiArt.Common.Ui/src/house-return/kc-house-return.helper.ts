// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the fragment of the return page: kc1=<attempt>.<release>, the same with .restricted behind it, kc1=<attempt>.refused,
 * once=<value> of an emergency link, or start.<value> for the tab a proof begins in, where a missing or unusable value is null. Anything else is null.
 * @param fragment - The fragment without the #
 */
import { isKcHouseRelease } from '../house-way/kc-house-fragment.helper';
import { KcHouseReturn } from './kc-house-return.type';

const BACK = /^kc1=([0-9a-f]{32})\.([^.]+)(\.restricted)?$/;
const ONCE = /^once=(.*)$/;
const PROOF = /^start(?:\.(?:([0-9a-f]{32})|.*))?$/;

export function kcHouseReturnOf(fragment: string): KcHouseReturn | null {
  const proof = PROOF.exec(fragment);
  if (proof !== null) return { way: 'proof', value: proof[1] ?? null };
  const once = ONCE.exec(fragment);
  if (once !== null) return { way: 'once', value: once[1] };
  const back = BACK.exec(fragment);
  if (back === null) return null;
  const [, attemptId, outcome, restricted] = back;
  if (outcome === 'refused' && restricted === undefined) return { way: 'refused' };
  return isKcHouseRelease(outcome) ? { way: 'back', attemptId, release: outcome, restricted: restricted !== undefined } : null;
}
