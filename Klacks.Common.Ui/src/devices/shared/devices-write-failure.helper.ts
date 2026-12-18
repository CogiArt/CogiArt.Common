// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads a refused write of the device card into the texts it shows. A 400 is told apart by the fields the API names in the "errors" of
 * its problem details (Label, Scope; only the field name is read); a 400 that names neither gets the generic text. 409 means the owner
 * has the most active devices, 404 that the device no longer exists, the recovery restriction its own text, status 0 that the app does
 * not answer, any other status the generic text. A 401 gives no text and marks the session as ended.
 * @param status - HTTP status as statusOf gives it
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { errorKeyFor, hasProblemDetailsKey, HttpStatus } from '../../core';
import { DevicesErrorKeys } from './devices-error-keys.constants';
import { DevicesWriteResult } from './devices-write-result.interface';

const LABEL_FIELD = 'Label';
const SCOPE_FIELD = 'Scope';

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.CONFLICT]: DevicesErrorKeys.TOO_MANY,
  [HttpStatus.NOT_FOUND]: DevicesErrorKeys.GONE,
};

export const DEVICES_WRITE_OK: DevicesWriteResult = { labelErrorKey: null, scopeErrorKey: null, errorKey: null, sessionEnded: false };

export function devicesWriteFailure(status: number, body: unknown): DevicesWriteResult {
  if (status === HttpStatus.UNAUTHORIZED) return { ...DEVICES_WRITE_OK, sessionEnded: true };
  if (status === HttpStatus.BAD_REQUEST) {
    const labelErrorKey = hasProblemDetailsKey(body, LABEL_FIELD) ? DevicesErrorKeys.LABEL : null;
    const scopeErrorKey = hasProblemDetailsKey(body, SCOPE_FIELD) ? DevicesErrorKeys.SCOPE : null;
    if (labelErrorKey !== null || scopeErrorKey !== null) return { ...DEVICES_WRITE_OK, labelErrorKey, scopeErrorKey };
  }
  return { ...DEVICES_WRITE_OK, errorKey: errorKeyFor(status, STATUS_KEYS) };
}
