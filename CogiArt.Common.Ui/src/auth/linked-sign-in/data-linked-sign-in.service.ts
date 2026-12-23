// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the shared sign-in below the app's API base (KC_API_BASE). The asking app calls start and finish, the answering
 * app approve. Request and release values pass through and are never kept or logged here.
 * @param attemptId - The attempt the app's server opened
 * @param release - The value that came back to this window with the answer
 * @param request - What the asking app's server made, passed on by the shell
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE } from '../../core';
import { KcLinkedSignInRoutes } from './kc-linked-sign-in.constants';
import { KcSignInApproval } from './kc-sign-in-approval.interface';
import { KcSignInStart } from './kc-sign-in-start.interface';

@Injectable({ providedIn: 'root' })
export class DataLinkedSignInService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  start(): Observable<KcSignInStart> {
    return this.http.post<KcSignInStart>(this.url(KcLinkedSignInRoutes.START), null);
  }

  finish(attemptId: string, release: string): Observable<void> {
    return this.http.post<void>(this.url(KcLinkedSignInRoutes.FINISH), { attemptId, release });
  }

  approve(request: string): Observable<KcSignInApproval> {
    return this.http.post<KcSignInApproval>(this.url(KcLinkedSignInRoutes.APPROVE), { request });
  }

  private url(route: string): string {
    return `${this.apiBase}${route}`;
  }
}
