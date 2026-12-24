// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text of a failed start or finish: the reason the app's server names, else by the status.
 * @param error - What the call failed with
 * @param fallback - The text of a 409 without a known reason
 */
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus, statusOf } from '../core';

export const KC_HOUSE_UNREACHABLE_KEY = 'auth.house.unreachable';

const BY_REASON: ReadonlyMap<unknown, string> = new Map([
  ['not-linked', 'auth.house.not-linked'],
  ['no-right', 'auth.house.no-right'],
  ['sign-out-pending', 'auth.house.sign-out-pending'],
  ['unreachable', KC_HOUSE_UNREACHABLE_KEY],
  ['too-many', 'auth.house.too-many'],
  ['link-ended', 'auth.house.link-ended'],
  ['start-again', 'auth.house.start-again'],
  ['restricted', 'auth.house.restricted-proof'],
]);

export function kcHouseFailureKey(error: unknown, fallback = KC_HOUSE_UNREACHABLE_KEY): string {
  const status = statusOf(error);
  if (status === HttpStatus.TOO_MANY_REQUESTS) return 'auth.house.too-many';
  if (status === HttpStatus.UNAUTHORIZED) return 'auth.house.signed-out';
  const reason: unknown = error instanceof HttpErrorResponse ? (error.error as { reason?: unknown } | null)?.reason : undefined;
  return BY_REASON.get(reason) ?? (status === HttpStatus.CONFLICT ? fallback : KC_HOUSE_UNREACHABLE_KEY);
}
