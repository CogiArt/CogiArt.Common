// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the session routes below the app's API base (KC_API_BASE), through the app's HttpClient (the session cookie goes
 * along by itself; headers the app needs come from its interceptors). Every write is sent once, with no retry. Passwords, codes,
 * secrets and recovery codes pass through and are never kept or logged here.
 * @param page - The page of the sign-in log, counted from 1
 * @param pageSize - Rows per page
 * @param background - True where nobody asked for the read, so it does not count as use of the session
 * @param ids - The notices the owner has seen
 */
import { KC_OWN_PROOF_ACTIONS } from '../own-proof/kc-own-proof-actions.constants';
import { ownProofContext } from '../own-proof/kc-own-proof-context.helper';
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { KC_API_BASE, kcBackgroundContext } from '../../core';
import { AuthRoutes } from './auth-routes.constants';
import { OwnerNotices } from './owner-notices.interface';
import { RecoveryCodes } from './recovery-codes.interface';
import { SecondFactorStatus } from './second-factor-status.interface';
import { SessionState } from './session-state.interface';
import { SetupRequest } from './setup-request.interface';
import { SignInEventPage } from './sign-in-event-page.interface';
import { SignInRequest } from './sign-in-request.interface';
import { TotpEnrolment } from './totp-enrolment.interface';

@Injectable({ providedIn: 'root' })
export class DataAuthService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  state(): Observable<SessionState> {
    return this.http.get<SessionState>(this.url(AuthRoutes.STATE));
  }

  checkSetupCode(setupCode: string): Observable<void> {
    return this.http.post<void>(this.url(AuthRoutes.SETUP_CODE), { setupCode });
  }

  startSetupAuthenticator(setupCode: string | undefined): Observable<TotpEnrolment> {
    return this.http.post<TotpEnrolment>(this.url(AuthRoutes.SETUP_AUTHENTICATOR), { setupCode });
  }

  setUp(body: SetupRequest): Observable<RecoveryCodes | null> {
    return this.http.post<RecoveryCodes | null>(this.url(AuthRoutes.SETUP), body);
  }

  signIn(body: SignInRequest): Observable<void> {
    return this.http.post<void>(this.url(AuthRoutes.LOGIN), body);
  }

  signOut(): Observable<void> {
    return this.http.post<void>(this.url(AuthRoutes.LOGOUT), {});
  }

  stepUp(password: string, code: string | undefined): Observable<void> {
    return this.http.post<void>(this.url(AuthRoutes.STEP_UP), { password, code });
  }

  secondFactor(): Observable<SecondFactorStatus> {
    return this.http.get<SecondFactorStatus>(this.url(AuthRoutes.SECOND_FACTOR));
  }

  startTotp(currentCode: string | undefined): Observable<TotpEnrolment> {
    return this.http.post<TotpEnrolment>(this.url(AuthRoutes.TOTP_ENROLMENT), { currentCode }, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.totpStart) });
  }

  confirmTotp(code: string): Observable<RecoveryCodes> {
    return this.http.post<RecoveryCodes>(this.url(AuthRoutes.TOTP), { code });
  }

  disableTotp(code: string | undefined): Observable<void> {
    return this.http.post<void>(this.url(AuthRoutes.TOTP_DISABLE), { code }, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.totpDisable) });
  }

  renewRecoveryCodes(currentCode: string | undefined): Observable<RecoveryCodes> {
    return this.http.post<RecoveryCodes>(this.url(AuthRoutes.RECOVERY_CODES), { currentCode }, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.recoveryCodes) });
  }

  events(): Observable<SignInEventPage> {
    return this.http.post<SignInEventPage>(this.url(AuthRoutes.EVENTS), null, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.signInLog) });
  }

  resetStands(): Observable<boolean> {
    return this.http.get<{ reset: boolean }>(this.url(AuthRoutes.EVENTS_RESET)).pipe(map((state) => state.reset));
  }

  notices(background = false): Observable<OwnerNotices> {
    return this.http.get<OwnerNotices>(this.url(AuthRoutes.NOTICES), { context: kcBackgroundContext(background) });
  }

  noticesSeen(ids: readonly string[]): Observable<void> {
    return this.http.post<void>(this.url(AuthRoutes.NOTICES_SEEN), { ids });
  }

  private url(route: string): string {
    return `${this.apiBase}${route}`;
  }
}