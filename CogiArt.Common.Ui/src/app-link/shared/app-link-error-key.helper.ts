// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of a failed AppLink call: the text of the problem title or of the code "access-data-moved", "confirm your sign-in" for a 403 that asks for a fresh one,
 * the restricted and unreachable texts of the library, else the generic one. A 401 gives null (the sign-in page takes over).
 * @param error - What the HttpClient gave
 */
import { HttpErrorResponse } from '@angular/common/http';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { FRESH_SIGN_IN_HEADER, FRESH_SIGN_IN_REQUIRED, HOUSE_UNREACHABLE_VALUE, NOT_FROM_HERE_VALUE } from '../../auth/shared/auth-routes.constants';
import { OWN_PROOF_VALUE } from '../../auth/own-proof/kc-own-proof.constants';
import { errorKeyFor, HttpStatus, problemTitle, statusOf } from '../../core';
import { ACCESS_DATA_MOVED_CODE, APP_LINK_ACCESS_DATA_MOVED_KEY, APP_LINK_TITLE_KEYS } from './app-link-error-keys.constants';

export function appLinkErrorKey(error: unknown): string | null {
  const status = statusOf(error);
  if (status === HttpStatus.UNAUTHORIZED) return null;
  const response = error instanceof HttpErrorResponse ? error : null;
  if (response?.headers.get(FRESH_SIGN_IN_HEADER) === NOT_FROM_HERE_VALUE) {
    return AuthErrorKeys.NOT_FROM_HERE;
  }
  if (response?.headers.get(FRESH_SIGN_IN_HEADER) === HOUSE_UNREACHABLE_VALUE) {
    return AuthErrorKeys.HOUSE_UNREACHABLE;
  }
  if (status === HttpStatus.FORBIDDEN && response?.headers.get(FRESH_SIGN_IN_HEADER) === FRESH_SIGN_IN_REQUIRED) {
    return AuthErrorKeys.FRESH_SIGN_IN;
  }
  if (response?.headers.get(FRESH_SIGN_IN_HEADER) === OWN_PROOF_VALUE && status !== HttpStatus.TOO_MANY_REQUESTS) {
    return AuthErrorKeys.PROOF_NEEDED;
  }
  const title = problemTitle(response?.error);
  if (title !== null && Object.hasOwn(APP_LINK_TITLE_KEYS, title)) return APP_LINK_TITLE_KEYS[title];
  const body = response?.error as { readonly code?: unknown } | null | undefined;
  if (status === HttpStatus.CONFLICT && body?.code === ACCESS_DATA_MOVED_CODE) return APP_LINK_ACCESS_DATA_MOVED_KEY;
  return errorKeyFor(status, {});
}
