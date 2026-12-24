// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * True for the 409 the API gives when the owner's sign-in changed while a lasting access was being stored; trying again works.
 * @param status - HTTP status of the refused request
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { HttpStatus } from './http-status.constants';

const ACCESS_DATA_MOVED_CODE = 'access-data-moved';

export function accessDataMoved(status: number, body: unknown): boolean {
  return status === HttpStatus.CONFLICT && (body as { readonly code?: unknown } | null | undefined)?.code === ACCESS_DATA_MOVED_CODE;
}
