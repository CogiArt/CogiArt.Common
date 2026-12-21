// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one rule of the loaders for an answer: a value, or the status of the failure; a failure becomes the i18n key of its
 * text, except a 401, which gives none (the session interceptor opens the sign-in page), and a failure the app handles itself
 * (KC_ERROR_HANDLED_BY_APP), which gives none either.
 * @param request - The request of the loader
 * @param handledByApp - True for an error the app handles itself (default: none)
 * @param answer - The answer of that request
 */
import { catchError, map, Observable, of } from 'rxjs';
import { HttpStatus } from './http-status.constants';
import { errorKeyFor } from './error-key.helper';
import { statusOf } from './http-status.helper';
import { LoadAnswer } from './load-answer.type';

export function toLoadAnswer<TValue>(
  request: Observable<TValue>,
  handledByApp: (error: unknown) => boolean = () => false,
): Observable<LoadAnswer<TValue>> {
  return request.pipe(
    map((value): LoadAnswer<TValue> => ({ ok: true, value })),
    catchError((error: unknown) =>
      of<LoadAnswer<TValue>>(
        handledByApp(error) ? { ok: false, status: statusOf(error), handledByApp: true } : { ok: false, status: statusOf(error) },
      ),
    ),
  );
}

export function errorKeyOfLoad<TValue>(answer: LoadAnswer<TValue>): string | null {
  if (answer.ok || answer.status === HttpStatus.UNAUTHORIZED || answer.handledByApp === true) return null;
  return errorKeyFor(answer.status, {});
}
