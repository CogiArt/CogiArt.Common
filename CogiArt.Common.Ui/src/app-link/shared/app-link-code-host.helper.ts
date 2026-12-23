// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The host a link code leads to, for the question that asks for the own proof. Mirrors the code format of the API
 * ("cogiart-link1.<address>.<secret>", Base64url); the API alone decides whether the code is accepted.
 * @param code - What the owner pasted
 */
const CODE_PREFIX = 'cogiart-link1';
const PART_COUNT = 3;

export function appLinkCodeHost(code: string): string {
  const parts = code.trim().split('.');
  if (parts.length !== PART_COUNT || parts[0] !== CODE_PREFIX) return '';
  try {
    const address = atob(parts[1].replace(/-/g, '+').replace(/_/g, '/'));
    return URL.canParse(address) ? new URL(address).host : '';
  } catch {
    return '';
  }
}
