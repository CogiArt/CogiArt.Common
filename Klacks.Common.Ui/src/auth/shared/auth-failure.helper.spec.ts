// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { AuthErrorKeys } from './auth-error-keys.constants';
import { isRecoveryRestricted } from '../../core';
import { authFailure } from './auth-failure.helper';

const refused = (status: number, headers: Record<string, string> = {}, error: unknown = null): HttpErrorResponse =>
  new HttpErrorResponse({ status, headers: new HttpHeaders(headers), error });

describe('authFailure', () => {
  it.each([
    [401, AuthErrorKeys.WRONG],
    [403, AuthErrorKeys.SETUP_CODE],
    [404, AuthErrorKeys.NO_ENROLMENT],
    [409, AuthErrorKeys.NOT_POSSIBLE],
    [422, AuthErrorKeys.CODE_WRONG],
    [500, 'errors.generic'],
    [0, 'errors.unreachable'],
  ])('reads status %s as %s', (status, key) => {
    expect(authFailure(refused(status)).errorKey).toBe(key);
  });

  it('reads a 400 that names the field Code as a missing code, any other 400 as the password rules', () => {
    expect(authFailure(refused(400, {}, { errors: { Code: ['required'] } })).errorKey).toBe(AuthErrorKeys.CODE_REQUIRED);
    expect(authFailure(refused(400, {}, { errors: { Password: ['x'] } })).errorKey).toBe(AuthErrorKeys.PASSWORD_RULES);
  });

  it('reads 429 with the seconds of Retry-After', () => {
    expect(authFailure(refused(429, { 'Retry-After': '42' }))).toEqual({ errorKey: AuthErrorKeys.TOO_MANY, retryAfterSeconds: 42, freshSignInRequired: false });
    expect(authFailure(refused(429)).retryAfterSeconds).toBeNull();
  });

  it('reads 403 with the fresh sign-in header as a step-up first', () => {
    expect(authFailure(refused(403, { 'X-Kc-Fresh-Sign-In': 'required' }))).toEqual({
      errorKey: AuthErrorKeys.FRESH_SIGN_IN,
      retryAfterSeconds: null,
      freshSignInRequired: true,
    });
  });

  it('reads 403 with the restricted header as the recovery restriction, never as a step-up, also when both headers come', () => {
    const restricted = refused(403, { 'X-Kc-Restricted': 'recovery', 'X-Kc-Fresh-Sign-In': 'required' });

    expect(authFailure(restricted)).toEqual({ errorKey: AuthErrorKeys.RECOVERY_RESTRICTED, retryAfterSeconds: null, freshSignInRequired: false });
    expect(isRecoveryRestricted(restricted)).toBe(true);
    expect(isRecoveryRestricted(refused(403))).toBe(false);
    expect(isRecoveryRestricted(refused(401, { 'X-Kc-Restricted': 'recovery' }))).toBe(false);
  });
});
