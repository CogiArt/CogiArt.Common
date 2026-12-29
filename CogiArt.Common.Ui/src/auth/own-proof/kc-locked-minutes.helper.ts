// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * In how many minutes a locked own proof works again, from the Retry-After seconds of the answer; undefined where it names none.
 * @param failure - The refused request
 */
import { HttpErrorResponse } from '@angular/common/http';

const RETRY_AFTER_HEADER = 'Retry-After';
const SECONDS_PER_MINUTE = 60;

export function kcLockedMinutes(failure: unknown): number | undefined {
  const seconds = failure instanceof HttpErrorResponse ? Number(failure.headers.get(RETRY_AFTER_HEADER)) : NaN;
  return Number.isFinite(seconds) && seconds > 0 ? Math.ceil(seconds / SECONDS_PER_MINUTE) : undefined;
}
