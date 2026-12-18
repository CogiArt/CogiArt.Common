// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Small helpers of the Auth forms: the text of a refusal (the key and, for 429, the seconds as the parameter "seconds") and the value
 * of an input event.
 * @param failure - The refusal of the API
 * @param event - The input event of a field
 */
import { AuthErrorText } from './auth-error-text.interface';
import { AuthFailure } from './auth-failure.interface';

export function authErrorText(failure: AuthFailure): AuthErrorText {
  return { key: failure.errorKey, params: { seconds: failure.retryAfterSeconds ?? 0 } };
}

export function inputValue(event: Event): string {
  return (event.target as HTMLInputElement).value;
}