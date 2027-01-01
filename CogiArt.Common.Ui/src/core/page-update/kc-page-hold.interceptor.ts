// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Holds the page while a request of HttpClient is under way, so KcPageUpdateService never loads it again over an unanswered
 * request. One that only reads or runs in the background is marked as repeatable. provideCogiArtCommon registers it.
 * @param request - The request that runs
 * @param next - The rest of the chain
 */
import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { defer, finalize } from 'rxjs';
import { KC_BACKGROUND_REQUEST } from '../background/kc-background-request.token';
import { KcPageHoldService } from './kc-page-hold.service';
import { KC_PAGE_READING_METHODS } from './kc-page-update.constants';

export const kcPageHoldInterceptor: HttpInterceptorFn = (request, next) => {
  const holds = inject(KcPageHoldService);
  const repeatable = KC_PAGE_READING_METHODS.has(request.method) || request.context.get(KC_BACKGROUND_REQUEST);
  return defer(() => {
    const release = holds.hold(() => true, repeatable);
    return defer(() => next(request)).pipe(finalize(release));
  });
};
