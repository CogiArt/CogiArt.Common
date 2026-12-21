// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The HTTP status of a failed request: 0 when the API was not reachable or the error is not an HTTP error, HttpStatus.RECOVERY_RESTRICTED
 * for a 403 with the restricted mark (isRecoveryRestricted), so errorKeyFor shows the restricted text in every card.
 * @param error - The error an HttpClient observable emitted
 */
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus } from './http-status.constants';
import { RECOVERY_RESTRICTED, RECOVERY_RESTRICTED_HEADER } from './recovery-restriction.constants';

export function statusOf(error: unknown): number {
  if (isRecoveryRestricted(error)) return HttpStatus.RECOVERY_RESTRICTED;
  return error instanceof HttpErrorResponse ? error.status : HttpStatus.UNREACHABLE;
}

/**
 * Tells whether a refusal is the recovery restriction: 403 with RECOVERY_RESTRICTED_HEADER = RECOVERY_RESTRICTED.
 * @param error - The error an HttpClient observable emitted
 */
export function isRecoveryRestricted(error: unknown): boolean {
  return (
    error instanceof HttpErrorResponse &&
    error.status === HttpStatus.FORBIDDEN &&
    error.headers.get(RECOVERY_RESTRICTED_HEADER) === RECOVERY_RESTRICTED
  );
}
