// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The two fragments of the way through the address: kcHouseRequestOf reads the request the app sent along, kcHouseWayBack builds
 * the address the answer goes back to, null for anything but the return page of an app. isKcHouseRelease takes only the form the
 * server writes (32 bytes as unpadded Base64url), so a release is never mistaken for the word refused.
 * @param request - The fragment of the house page, without the #
 * @param returnAddress - The address the house's server named
 * @param attemptId - The attempt of the request
 * @param outcome - The release, possibly with .restricted behind it, or refused
 */
import { parseKcHouseOrigin } from './kc-house-origin.helper';
import { KcHouseKind } from './kc-house-kind.type';
import { KC_HOUSE_RETURN_PATH } from './kc-house.constants';

const REQUEST = /^cogiart-signin1\.[0-9a-f]{32}\.([0-9a-f]{32})\.[0-9a-f]{64}\.(open|fresh)$/;

const RELEASE = /^[A-Za-z0-9_-]{43}$/;

export function isKcHouseRelease(release: string): boolean {
  return RELEASE.test(release);
}

export function kcHouseRequestOf(request: string): { attemptId: string; kind: KcHouseKind } | null {
  const parts = REQUEST.exec(request);
  return parts === null ? null : { attemptId: parts[1], kind: parts[2] as KcHouseKind };
}

export function kcHouseWayBack(returnAddress: string | null, attemptId: string, outcome: string): string | null {
  if (returnAddress === null || !returnAddress.endsWith(KC_HOUSE_RETURN_PATH)) return null;
  if (parseKcHouseOrigin(returnAddress.slice(0, -KC_HOUSE_RETURN_PATH.length)) === null) return null;
  return `${returnAddress}#kc1=${attemptId}.${outcome}`;
}
