// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Answers the API's demand for an own proof: asks for password and code in a dialog and sends the same request once more with them.
 * A wrong answer asks again, a cancel gives the caller the first refusal. The proof only goes to the page's own origin, over the
 * fetch backend with redirects refused (XMLHttpRequest would follow them unseen, so nothing is sent there). An app of a place with
 * the own proof registers it with withInterceptors; it never acts on other answers.
 */
import { HttpBackend, HttpErrorResponse, HttpInterceptorFn, HttpXhrBackend } from '@angular/common/http';
import { inject, Injector } from '@angular/core';
import { catchError, Observable, switchMap, throwError } from 'rxjs';
import { HttpStatus, problemTitle } from '../../core';
import { KC_DIALOG_OPENER } from '../../core/dialog';
import { FRESH_SIGN_IN_HEADER } from '../shared/auth-routes.constants';
import { KC_OWN_PROOF_ACTION } from './kc-own-proof-action.token';
import { KcOwnProofDialogComponent } from './kc-own-proof-dialog.component';
import { KcOwnProofQuestion } from './kc-own-proof-question.interface';
import { KcOwnProofTurns } from './kc-own-proof-turns.service';
import { isOwnOrigin, ownProofHeaderValue } from './kc-own-proof-request.helper';
import { OWN_PROOF_HEADER, OWN_PROOF_VALUE } from './kc-own-proof.constants';
import { KcOwnProof } from './kc-own-proof.interface';

const UNPROCESSABLE = 422;
const AUTHENTICATOR_REQUIRED_TITLE = 'authenticatorRequired';
const WRONG_KEY = 'auth.proof.wrong';
const CODE_USED_TITLE = 'codeUsed';
const CODE_USED_KEY = 'auth.proof.code-used';

export const kcOwnProofInterceptor: HttpInterceptorFn = (request, next) => {
  const dialogs = inject(KC_DIALOG_OPENER);
  const injector = inject(Injector);
  const backend = inject(HttpBackend);
  const action = request.context.get(KC_OWN_PROOF_ACTION);
  const turns = inject(KcOwnProofTurns);

  const open = (question: Omit<KcOwnProofQuestion, 'action'>): Observable<KcOwnProof | null> =>
    new Observable((subscriber) => {
      const dialog = dialogs.open(KcOwnProofDialogComponent, {
        injector,
        titleId: 'kc-own-proof-title',
        configure: (component) => component.configure({ ...question, action }),
      });
      const answer = (proof: KcOwnProof | null): void => {
        subscriber.next(proof);
        subscriber.complete();
      };
      dialog.result.then(answer, () => answer(null));
      return () => dialog.dismiss();
    });

  const ask = (question: Omit<KcOwnProofQuestion, 'action'>): Observable<KcOwnProof | null> => turns.take(() => open(question), null);

  const handle = (error: unknown, first: unknown): Observable<never> | ReturnType<typeof next> => {
    if (!(error instanceof HttpErrorResponse) || error.headers.get(FRESH_SIGN_IN_HEADER) !== OWN_PROOF_VALUE) {
      return throwError(() => error);
    }
    const noAuthenticator = error.status === HttpStatus.CONFLICT && problemTitle(error.error) === AUTHENTICATOR_REQUIRED_TITLE;
    const locked = error.status === HttpStatus.TOO_MANY_REQUESTS;
    if (noAuthenticator || locked) {
      return ask({ mode: locked ? 'locked' : 'no-authenticator', errorKey: null }).pipe(switchMap(() => throwError(() => first)));
    }
    const asks = error.status === HttpStatus.FORBIDDEN || error.status === UNPROCESSABLE;
    if (!asks || backend instanceof HttpXhrBackend || !isOwnOrigin(request.url)) return throwError(() => error);
    return ask({ mode: 'confirm', errorKey: error.status !== UNPROCESSABLE ? null : problemTitle(error.error) === CODE_USED_TITLE ? CODE_USED_KEY : WRONG_KEY }).pipe(
      switchMap((proof) => {
        if (proof === null) return throwError(() => first);
        const proven = request.clone({ setHeaders: { [OWN_PROOF_HEADER]: ownProofHeaderValue(proof) }, redirect: 'error' });
        return next(proven).pipe(catchError((failure: unknown) => handle(failure, first)));
      }),
    );
  };

  return next(request).pipe(catchError((error: unknown) => handle(error, error)));
};
