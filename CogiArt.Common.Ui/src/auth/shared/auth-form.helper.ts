// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Small helpers of the Auth forms: the text of a refusal (the key and, for 429, the seconds as the parameter "seconds") and the value
 * of an input event. Where there is no second step a wrong answer names the password alone; with one it never says which part was wrong.
 * @param failure - The refusal of the API
 * @param secondStep - The form asked for a code besides the password
 * @param event - The input event of a field
 */
import { AuthErrorKeys } from './auth-error-keys.constants';
import { AuthErrorText } from './auth-error-text.interface';
import { AuthFailure } from './auth-failure.interface';

export function authErrorText(failure: AuthFailure, secondStep = true): AuthErrorText {
  const passwordAlone = !secondStep && failure.errorKey === AuthErrorKeys.WRONG;
  const key = passwordAlone ? AuthErrorKeys.WRONG_PASSWORD : failure.errorKey;
  return { key, params: { seconds: failure.retryAfterSeconds ?? 0 } };
}

export function inputValue(event: Event): string {
  return (event.target as HTMLInputElement).value;
}