// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * KC_ERROR_HANDLED_BY_APP - optional; tells the library that the app itself already handles a failure (for example its own recovery
 * prompt or re-authentication, also an error type of its own thrown by one of its interceptors), so the library shows no text and no
 * toast for it. The step still counts as failed: a choice goes back to the stored value, a form stays open with what was typed, and a
 * flow that ends at an ended session ends too. Default: the app handles none. injectErrorHandledByApp gives the check; the library
 * calls it with the raw error of every failure it would show or toast, before any HTTP-specific mapping, so the predicate receives
 * any value (an HttpErrorResponse, an Error of the app, anything an observable emitted) and narrows it itself, e.g. with
 * `error instanceof HttpErrorResponse`. Call injectErrorHandledByApp in an injection context.
 * @param error - The raw error a request or an interceptor emitted
 */
import { inject, InjectionToken } from '@angular/core';

export type KcErrorHandledByApp = (error: unknown) => boolean;

const HANDLES_NONE: KcErrorHandledByApp = () => false;

export const KC_ERROR_HANDLED_BY_APP = new InjectionToken<KcErrorHandledByApp>('KC_ERROR_HANDLED_BY_APP', {
  providedIn: 'root',
  factory: () => HANDLES_NONE,
});

export function injectErrorHandledByApp(): KcErrorHandledByApp {
  return inject(KC_ERROR_HANDLED_BY_APP);
}