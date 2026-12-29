// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Answers the API's demand for an own proof: asks for password and code in a dialog and sends the same request once more with them.
 * Where the API says a passkey is offered, the dialog only confirms or cancels and the request is proven with a passkey bound to its
 * method, path and body; a small window then never asks for password and code. Inside the frame around the apps nothing is
 * asked: every such demand goes to the caller, the proof is given on the own page.
 * A wrong answer asks again, a cancel gives the caller the first refusal. The proof only goes to the page's own origin, over the
 * fetch backend with redirects refused (XMLHttpRequest would follow them unseen, so nothing is sent there). An app of a place with
 * the own proof registers it with withInterceptors; it never acts on other answers.
 */
import { kcLockedMinutes } from './kc-locked-minutes.helper';
import { HttpBackend, HttpErrorResponse, HttpEvent, HttpInterceptorFn, HttpResponse, HttpXhrBackend } from '@angular/common/http';
import { inject, Injector } from '@angular/core';
import { catchError, from, map, Observable, of, switchMap, tap, throwError } from 'rxjs';
import { HttpStatus, problemTitle } from '../../core';
import { KC_DIALOG_OPENER } from '../../core/dialog';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { DataPasskeyService } from '../passkey/data-passkey.service';
import { KcPasskeyBrowser } from '../passkey/kc-passkey-browser.service';
import { bodySha256, canBindBody, passkeyHeaderValue, proofPath } from '../passkey/kc-passkey-request.helper';
import { FRESH_SIGN_IN_HEADER } from '../shared/auth-routes.constants';
import { KC_OWN_PROOF_ACTION } from './kc-own-proof-action.token';
import { KcOwnProofDialogComponent } from './kc-own-proof-dialog.component';
import { KcOwnProofQuestion } from './kc-own-proof-question.interface';
import { KC_OWN_PROOF_SMALL_WINDOW } from './kc-own-proof-small-window.token';
import { KcOwnProofTurns } from './kc-own-proof-turns.service';
import { isOwnOrigin, ownProofHeaderValue } from './kc-own-proof-request.helper';
import { OWN_PROOF_HEADER, OWN_PROOF_VALUE, WINDOW_STEP_HEADER } from './kc-own-proof.constants';
import { KcWindowStep } from './kc-window-step.service';
import { KcOwnProof } from './kc-own-proof.interface';

const UNPROCESSABLE = 422;
const AUTHENTICATOR_REQUIRED_TITLE = 'authenticatorRequired';
const WRONG_KEY = 'auth.proof.wrong';
const CODE_USED_TITLE = 'codeUsed';
const CODE_USED_KEY = 'auth.proof.code-used';
const PASSKEY_OFFER_HEADER = 'X-Kc-Passkey';
const PASSKEY_OFFERED = 'offered';
const PASSWORD_REQUIRED_TITLE = 'passwordAndCodeRequired';
const PASSKEY_REFUSED_TITLE = 'passkeyRefused';
const PASSKEY_FAILED_KEY = 'auth.proof.passkey-failed';

type Answer = KcOwnProof | 'passkey' | 'password';

export const kcOwnProofInterceptor: HttpInterceptorFn = (incoming, next) => {
  const windowStep = inject(KcWindowStep);
  const held = windowStep.current();
  const marked = held !== null && incoming.method === held.method && incoming.url.includes(held.path) && isOwnOrigin(incoming.url);
  let request = incoming;
  if (marked) {
    if (incoming.context.get(KC_OWN_PROOF_ACTION) === null) incoming.context.set(KC_OWN_PROOF_ACTION, held.action);
    request = incoming.clone({ setHeaders: { [WINDOW_STEP_HEADER]: '1' } });
  }
  // One step, one proof: what follows the step's request once it has succeeded is not marked.
  const once = (events: Observable<HttpEvent<unknown>>): Observable<HttpEvent<unknown>> =>
    marked ? events.pipe(tap((event) => (event instanceof HttpResponse && windowStep.current() === held ? windowStep.release() : undefined))) : events;
  const dialogs = inject(KC_DIALOG_OPENER);
  const injector = inject(Injector);
  const backend = inject(HttpBackend);
  const action = request.context.get(KC_OWN_PROOF_ACTION);
  const turns = inject(KcOwnProofTurns);

  const passkeys = inject(DataPasskeyService);
  const browser = inject(KcPasskeyBrowser);
  const smallWindow = inject(KC_OWN_PROOF_SMALL_WINDOW);
  const inFrame = inject(KC_FRAME_OUTSIDE, { optional: true }) !== null;

  const open = (question: Omit<KcOwnProofQuestion, 'action'>): Observable<Answer | null> =>
    new Observable((subscriber) => {
      const dialog = dialogs.open(KcOwnProofDialogComponent, {
        injector,
        titleId: 'kc-own-proof-title',
        configure: (component) => component.configure({ ...question, action }),
      });
      const answer = (given: Answer | null): void => {
        subscriber.next(given);
        subscriber.complete();
      };
      dialog.result.then(answer, () => answer(null));
      return () => dialog.dismiss();
    });

  const ask = (question: Omit<KcOwnProofQuestion, 'action'>): Observable<Answer | null> => turns.take(() => open(question), null);

  const send = (header: string, first: unknown, passkey: boolean) => {
    const proven = request.clone({ setHeaders: { [OWN_PROOF_HEADER]: header }, redirect: 'error' });
    return next(proven).pipe(catchError((failure: unknown) => handle(failure, first, passkey)));
  };

  const password = (errorKey: string | null, first: unknown): Observable<HttpEvent<unknown>> =>
    ask({ mode: 'confirm', errorKey }).pipe(
      switchMap((proof) => (proof === null || typeof proof === 'string' ? throwError(() => first) : send(ownProofHeaderValue(proof), first, false))),
    );

  const passkey = (errorKey: string | null, first: unknown): Observable<HttpEvent<unknown>> =>
    ask({ mode: 'passkey', errorKey }).pipe(
      switchMap((answer) => {
        if (answer === 'password' && !smallWindow) return password(null, first);
        if (answer !== 'passkey') return throwError(() => first);
        return from(bodySha256(request)).pipe(
          switchMap((hash) => passkeys.proof(request.method, proofPath(request), hash)),
          switchMap(({ challengeId, options }) => from(browser.use(options)).pipe(map((credential) => passkeyHeaderValue({ challengeId, credential })))),
          map((header) => {
            if (header === null) throw new Error('too long');
            return header;
          }),
          // No challenge or no passkey: nothing was sent, the owner decides again.
          catchError((failure: unknown) => of({ failure })),
          switchMap((result) => {
            if (typeof result === 'string') return send(result, first, true);
            const status = result.failure instanceof HttpErrorResponse ? result.failure.status : 0;
            if (status === HttpStatus.TOO_MANY_REQUESTS) return ask({ mode: 'locked', errorKey: null, minutes: kcLockedMinutes(result.failure) }).pipe(switchMap(() => throwError(() => first)));
            return passkey(PASSKEY_FAILED_KEY, first);
          }),
        );
      }),
    );

  const handle = (error: unknown, first: unknown, usedPasskey: boolean): Observable<HttpEvent<unknown>> => {
    if (!(error instanceof HttpErrorResponse)) return throwError(() => error);
    const offered = error.headers.get(PASSKEY_OFFER_HEADER) === PASSKEY_OFFERED;
    const own = error.headers.get(FRESH_SIGN_IN_HEADER) === OWN_PROOF_VALUE;
    const needsPassword = usedPasskey && error.status === HttpStatus.FORBIDDEN && problemTitle(error.error) === PASSWORD_REQUIRED_TITLE;
    const refused = usedPasskey && error.status === UNPROCESSABLE && problemTitle(error.error) === PASSKEY_REFUSED_TITLE;
    if (!offered && !own && !needsPassword && !refused) return throwError(() => error);
    if (inFrame) return throwError(() => error);
    const noAuthenticator = error.status === HttpStatus.CONFLICT && problemTitle(error.error) === AUTHENTICATOR_REQUIRED_TITLE;
    const locked = error.status === HttpStatus.TOO_MANY_REQUESTS;
    if (noAuthenticator || locked) {
      return ask({ mode: locked ? 'locked' : 'no-authenticator', errorKey: null, minutes: locked ? kcLockedMinutes(error) : undefined }).pipe(switchMap(() => throwError(() => first)));
    }
    const asks = error.status === HttpStatus.FORBIDDEN || error.status === UNPROCESSABLE;
    if (!asks || backend instanceof HttpXhrBackend || !isOwnOrigin(request.url)) return throwError(() => error);
    if (needsPassword) {
      return smallWindow ? ask({ mode: 'whole-page', errorKey: null }).pipe(switchMap(() => throwError(() => first))) : password(null, first);
    }
    if (refused) return passkey(PASSKEY_FAILED_KEY, first);
    if (offered && canBindBody(request)) return passkey(null, first);
    // A body whose bytes are not known beforehand takes no passkey; a small window then does not ask for password and code either.
    if (offered && smallWindow) return ask({ mode: 'whole-page', errorKey: null }).pipe(switchMap(() => throwError(() => first)));
    const wrong = problemTitle(error.error) === CODE_USED_TITLE ? CODE_USED_KEY : WRONG_KEY;
    return password(error.status !== UNPROCESSABLE ? null : wrong, first);
  };

  return once(next(request).pipe(catchError((error: unknown) => handle(error, error, false))));
};
