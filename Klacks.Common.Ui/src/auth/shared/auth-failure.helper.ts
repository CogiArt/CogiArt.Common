// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads a refused request of the Auth area: 401 wrong password or code, 400 a missing code (the API names the field "Code") or broken
 * rules of the password, 403 a wrong setup code, (with the restricted header) a session opened with a recovery code that may not do this
 * (no step-up helps), or (with the fresh sign-in header) a step-up first, 404 no authenticator set-up waits,
 * 409 not possible now, 422 a wrong code, 429 too many attempts with the seconds of Retry-After; any other status the generic text.
 * @param error - What the HttpClient gave
 */
import { HttpErrorResponse } from '@angular/common/http';
import { errorKeyFor, hasProblemDetailsKey, HttpStatus, statusOf } from '../../core';
import { AuthErrorKeys } from './auth-error-keys.constants';
import { AuthFailure } from './auth-failure.interface';
import {
  FRESH_SIGN_IN_HEADER,
  FRESH_SIGN_IN_REQUIRED,
  RECOVERY_RESTRICTED,
  RECOVERY_RESTRICTED_HEADER,
  RETRY_AFTER_HEADER,
} from './auth-routes.constants';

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
    return { errorKey: AuthErrorKeys.RECOVERY_RESTRICTED, retryAfterSeconds: null, freshSignInRequired: false };
  }
  if (status === HttpStatus.FORBIDDEN && response?.headers.get(FRESH_SIGN_IN_HEADER) === FRESH_SIGN_IN_REQUIRED) {
    return { errorKey: AuthErrorKeys.FRESH_SIGN_IN, retryAfterSeconds: null, freshSignInRequired: true };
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

/**
 * Tells whether a refusal is the recovery restriction (403 with the restricted header): the session was opened with a recovery code and
 * may not do this; the app shows AuthErrorKeys.RECOVERY_RESTRICTED instead of its own refusal text.
 * @param error - What the HttpClient gave
 */
export function isRecoveryRestricted(error: unknown): boolean {
  return (
    error instanceof HttpErrorResponse &&
    error.status === HttpStatus.FORBIDDEN &&
    error.headers.get(RECOVERY_RESTRICTED_HEADER) === RECOVERY_RESTRICTED
  );
}
