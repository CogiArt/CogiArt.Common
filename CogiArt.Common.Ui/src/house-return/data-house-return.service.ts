// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the app's own server for the way through the address, below the app's API base. The release passes through and is
 * never kept or logged.
 * @param attemptId - The attempt the app's server opened
 * @param release - The value that came back in the address
 * @param value - The value of an emergency link
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KcLinkedSignInRoutes } from '../auth/linked-sign-in/kc-linked-sign-in.constants';
import { KC_API_BASE } from '../core';
import { KcHouseSource } from './kc-house-source.interface';
import { KcHouseStart } from './kc-house-start.interface';

const FRESH_START = '/app-link/sign-in/fresh/start';
const ONCE = '/app-link/sign-in/once';

@Injectable({ providedIn: 'root' })
export class DataHouseReturnService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  source(): Observable<KcHouseSource> {
    return this.http.get<KcHouseSource>(`${this.apiBase}${KcLinkedSignInRoutes.SOURCE_NAME}`);
  }

  start(): Observable<KcHouseStart> {
    return this.http.post<KcHouseStart>(`${this.apiBase}${KcLinkedSignInRoutes.START}`, null);
  }

  freshStart(): Observable<KcHouseStart> {
    return this.http.post<KcHouseStart>(`${this.apiBase}${FRESH_START}`, null);
  }

  /** Uses an emergency link; the value passes through like the release. */
  useOnce(value: string): Observable<void> {
    return this.http.post<void>(`${this.apiBase}${ONCE}`, { value });
  }

  finish(attemptId: string, release: string): Observable<{ kind?: string } | null> {
    return this.http.post<{ kind?: string } | null>(`${this.apiBase}${KcLinkedSignInRoutes.FINISH}`, { attemptId, release });
  }
}
