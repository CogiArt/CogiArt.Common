// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the shared sign-in below the app's API base (KC_API_BASE). The asking app calls start and finish, the answering
 * app approve. sourceName asks, without a session, who the source is. Request and release values pass through and are never kept or logged here.
 * @param attemptId - The attempt the app's server opened
 * @param release - The value that came back to this window with the answer
 * @param background - No click caused the call (silent attempt), so the server does not count it as use
 * @param request - What the asking app's server made, passed on by the shell
 * @param askingOrigin - The address of the window that asked, as the shell reports it; without it the server refuses
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE, kcBackgroundContext } from '../../core';
import { KcLinkedSignInRoutes } from './kc-linked-sign-in.constants';
import { KcSignInApproval } from './kc-sign-in-approval.interface';
import { KcSignInSourceName } from './kc-sign-in-source-name.interface';
import { KcSignInStart } from './kc-sign-in-start.interface';

@Injectable({ providedIn: 'root' })
export class DataLinkedSignInService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  start(background: boolean): Observable<KcSignInStart> {
    return this.http.post<KcSignInStart>(this.url(KcLinkedSignInRoutes.START), null, { context: kcBackgroundContext(background) });
  }

  finish(attemptId: string, release: string, background: boolean): Observable<void> {
    return this.http.post<void>(this.url(KcLinkedSignInRoutes.FINISH), { attemptId, release }, { context: kcBackgroundContext(background) });
  }

  approve(request: string, background: boolean, askingOrigin: string | null = null): Observable<KcSignInApproval> {
    const body = askingOrigin === null ? { request } : { request, askingOrigin };
    return this.http.post<KcSignInApproval>(this.url(KcLinkedSignInRoutes.APPROVE), body, { context: kcBackgroundContext(background) });
  }

  sourceName(): Observable<KcSignInSourceName> {
    return this.http.get<KcSignInSourceName>(this.url(KcLinkedSignInRoutes.SOURCE_NAME), { context: kcBackgroundContext(true) });
  }

  private url(route: string): string {
    return `${this.apiBase}${route}`;
  }
}
