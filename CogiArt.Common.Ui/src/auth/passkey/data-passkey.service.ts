// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the passkey routes below the app's API base (KC_API_BASE). Adding options and removing ask for password and code
 * through the own proof; challenges and credentials pass through and are never kept or logged here.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE } from '../../core';
import { KC_OWN_PROOF_ACTIONS } from '../own-proof/kc-own-proof-actions.constants';
import { ownProofContext } from '../own-proof/kc-own-proof-context.helper';
import { AuthRoutes } from '../shared/auth-routes.constants';
import { KcPasskeyChallenge } from './kc-passkey-challenge.interface';
import { KcPasskeyList } from './kc-passkey-list.interface';

@Injectable({ providedIn: 'root' })
export class DataPasskeyService {
  private readonly http = inject(HttpClient);
  private readonly url = `${inject(KC_API_BASE)}${AuthRoutes.PASSKEYS}`;

  list(): Observable<KcPasskeyList> {
    return this.http.get<KcPasskeyList>(this.url);
  }

  options(): Observable<KcPasskeyChallenge> {
    return this.http.post<KcPasskeyChallenge>(`${this.url}/options`, {}, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.passkeyAdd) });
  }

  register(challengeId: string, name: string, credential: Record<string, unknown>): Observable<void> {
    return this.http.post<void>(this.url, { challengeId, name, credential });
  }

  remove(id: string, name: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${encodeURIComponent(id)}`, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.passkeyRemove, name) });
  }

  /** A challenge bound to exactly one request. */
  proof(method: string, path: string, bodySha256: string | null): Observable<KcPasskeyChallenge> {
    return this.http.post<KcPasskeyChallenge>(`${this.url}/proof`, { method, path, bodySha256 });
  }
}
