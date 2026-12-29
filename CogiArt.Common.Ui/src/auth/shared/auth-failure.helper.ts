// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads a refused request of the Auth area: 401 wrong password or code, 400 a missing code (the API names the field "Code") or broken
 * rules of the password, 403 a wrong setup code, (with the restricted header) a session opened with a recovery code that may not do this
 * (no step-up helps), or (with the fresh sign-in header) a step-up first, 404 no authenticator set-up waits,
 * 409 not possible now, 422 a wrong code, 429 too many attempts with the seconds of Retry-After; any other status the generic text.
 * @param error - What the HttpClient gave
 */
import { HttpErrorResponse } from '@angular/common/http';
import { errorKeyFor, hasProblemDetailsKey, HttpStatus, isRecoveryRestricted, restrictedErrorKey, statusOf } from '../../core';
import { AuthErrorKeys } from './auth-error-keys.constants';
import { AuthFailure } from './auth-failure.interface';
import { OWN_PROOF_VALUE } from '../own-proof/kc-own-proof.constants';
import { FRESH_SIGN_IN_HEADER, FRESH_SIGN_IN_REQUIRED, HOUSE_UNREACHABLE_VALUE, NOT_FROM_HERE_VALUE, OWN_PAGE_VALUE, RETRY_AFTER_HEADER } from './auth-routes.constants';

const UNPROCESSABLE = 422;
const CODE_FIELD = 'Code';

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.UNAUTHORIZED]: AuthErrorKeys.WRONG,
  [HttpStatus.FORBIDDEN]: AuthErrorKeys.SETUP_CODE,
  [HttpStatus.NOT_FOUND]: AuthErrorKeys.NO_ENROLMENT,
  [HttpStatus.CONFLICT]: AuthErrorKeys.NOT_POSSIBLE,
  [UNPROCESSABLE]: AuthErrorKeys.CODE_WRONG,
  [HttpStatus.TOO_MANY_REQUESTS]: AuthErrorKeys.TOO_MANY,
};

export function authFailure(error: unknown): AuthFailure {
  const status = statusOf(error);
  const response = error instanceof HttpErrorResponse ? error : null;
  if (isRecoveryRestricted(error)) {
    return { errorKey: restrictedErrorKey(), retryAfterSeconds: null, freshSignInRequired: false };
  }
  if (status === HttpStatus.FORBIDDEN && response?.headers.get(FRESH_SIGN_IN_HEADER) === NOT_FROM_HERE_VALUE) {
    return { errorKey: AuthErrorKeys.NOT_FROM_HERE, retryAfterSeconds: null, freshSignInRequired: false };
  }
  if (status === HttpStatus.FORBIDDEN && response?.headers.get(FRESH_SIGN_IN_HEADER) === OWN_PAGE_VALUE) {
    return { errorKey: AuthErrorKeys.OWN_PAGE, retryAfterSeconds: null, freshSignInRequired: false };
  }
  if (response?.headers.get(FRESH_SIGN_IN_HEADER) === HOUSE_UNREACHABLE_VALUE) {
    return { errorKey: AuthErrorKeys.HOUSE_UNREACHABLE, retryAfterSeconds: null, freshSignInRequired: false };
  }
  if (status === HttpStatus.FORBIDDEN && response?.headers.get(FRESH_SIGN_IN_HEADER) === FRESH_SIGN_IN_REQUIRED) {
    return { errorKey: AuthErrorKeys.FRESH_SIGN_IN, retryAfterSeconds: null, freshSignInRequired: true };
  }
  if (response?.headers.get(FRESH_SIGN_IN_HEADER) === OWN_PROOF_VALUE && status !== HttpStatus.TOO_MANY_REQUESTS) {
    return { errorKey: AuthErrorKeys.PROOF_NEEDED, retryAfterSeconds: null, freshSignInRequired: false };
  }
  if (status === HttpStatus.BAD_REQUEST) {
    const key = hasProblemDetailsKey(response?.error, CODE_FIELD) ? AuthErrorKeys.CODE_REQUIRED : AuthErrorKeys.PASSWORD_RULES;
    return { errorKey: key, retryAfterSeconds: null, freshSignInRequired: false };
  }
  const retry = status === HttpStatus.TOO_MANY_REQUESTS ? Number(response?.headers.get(RETRY_AFTER_HEADER) ?? '') : Number.NaN;
  return {
    errorKey: errorKeyFor(status, STATUS_KEYS),
    retryAfterSeconds: Number.isFinite(retry) && retry > 0 ? retry : null,
    freshSignInRequired: false,
  };
}

