// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads the session state again when a call of the demo's pages answers 401 (the session ended or was revoked), so the root shows the
 * sign-in card. Answers of the session routes themselves are left to their cards (a 401 there is a wrong password or code).
 */
import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { HttpStatus } from '@cogiart/common/core';
import { AuthRoutes, SessionStateService } from '@cogiart/common/auth';

export const demoSessionInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(SessionStateService);
  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === HttpStatus.UNAUTHORIZED && !request.url.includes(AuthRoutes.STATE)) {
        session.load().subscribe();
      }
      return throwError(() => error);
    }),
  );
};