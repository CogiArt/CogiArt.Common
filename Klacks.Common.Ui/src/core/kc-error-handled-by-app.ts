// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * KC_ERROR_HANDLED_BY_APP - optional; tells the library that the app itself already handles a failed request (for example its own
 * recovery prompt or re-authentication), so the library shows no text and no toast for it. The step still counts as failed: a
 * choice goes back to the stored value, a form stays open with what was typed, and a flow that ends at an ended session ends too.
 * Default: the app handles none. injectErrorHandledByApp gives the check for any error a request emitted (only an
 * HttpErrorResponse can be handled by the app); call it in an injection context.
 * @param error - The error an HttpClient observable emitted
 */
import { HttpErrorResponse } from '@angular/common/http';
import { inject, InjectionToken } from '@angular/core';

export type KcErrorHandledByApp = (error: HttpErrorResponse) => boolean;

const HANDLES_NONE: KcErrorHandledByApp = () => false;

export const KC_ERROR_HANDLED_BY_APP = new InjectionToken<KcErrorHandledByApp>('KC_ERROR_HANDLED_BY_APP', {
  providedIn: 'root',
  factory: () => HANDLES_NONE,
});

export function injectErrorHandledByApp(): (error: unknown) => boolean {
  const handledByApp = inject(KC_ERROR_HANDLED_BY_APP);
  return (error) => error instanceof HttpErrorResponse && handledByApp(error);
}
