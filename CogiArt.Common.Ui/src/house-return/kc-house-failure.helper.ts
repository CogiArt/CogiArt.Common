// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text of a failed start or finish: the reason the app's server names, else by the status. Only a network failure and 502 to
 * 504 say that the house cannot be reached, which is worth another try; every other unknown answer means to start again.
 * @param error - What the call failed with
 */
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus, statusOf } from '../core';

export const KC_HOUSE_UNREACHABLE_KEY = 'auth.house.unreachable';
export const KC_HOUSE_START_AGAIN_KEY = 'auth.house.start-again';

const NO_ANSWER: ReadonlySet<number | null | undefined> = new Set([0, 502, 503, 504]);

const BY_REASON: ReadonlyMap<unknown, string> = new Map([
  ['not-linked', 'auth.house.not-linked'],
  ['no-proof', 'auth.house.no-proof'],
  ['no-right', 'auth.house.no-right'],
  ['sign-out-pending', 'auth.house.sign-out-pending'],
  ['unreachable', KC_HOUSE_UNREACHABLE_KEY],
  ['too-many', 'auth.house.too-many'],
  ['link-ended', 'auth.house.link-ended'],
  ['start-again', KC_HOUSE_START_AGAIN_KEY],
  ['restricted', 'auth.house.restricted-proof'],
]);

export function kcHouseFailureKey(error: unknown): string {
  const status = statusOf(error);
  if (status === HttpStatus.TOO_MANY_REQUESTS) return 'auth.house.too-many';
  if (status === HttpStatus.UNAUTHORIZED) return 'auth.house.signed-out';
  const reason: unknown = error instanceof HttpErrorResponse ? (error.error as { reason?: unknown } | null)?.reason : undefined;
  return BY_REASON.get(reason) ?? (NO_ANSWER.has(status) ? KC_HOUSE_UNREACHABLE_KEY : KC_HOUSE_START_AGAIN_KEY);
}
