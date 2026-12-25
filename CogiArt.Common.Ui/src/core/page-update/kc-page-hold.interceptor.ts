// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Holds the page while a request of HttpClient is under way, so KcPageUpdateService never loads it again over an unanswered
 * request. provideCogiArtCommon registers it.
 * @param request - The request that runs
 * @param next - The rest of the chain
 */
import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { defer, finalize } from 'rxjs';
import { KcPageHoldService } from './kc-page-hold.service';

export const kcPageHoldInterceptor: HttpInterceptorFn = (request, next) => {
  const holds = inject(KcPageHoldService);
  return defer(() => {
    const release = holds.hold(() => true);
    return defer(() => next(request)).pipe(finalize(release));
  });
};
