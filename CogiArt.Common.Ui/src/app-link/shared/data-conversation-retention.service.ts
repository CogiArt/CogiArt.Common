// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the conversation retention routes below the app's API base: read the setting, set it, take a waiting value back.
 * @param days - One of the choices the server offers
 */
import { HttpClient, HttpContext } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE } from '../../core';
import { ConversationRetention } from './conversation-retention.interface';
import { KC_RETENTION_ROUTE } from './retention-window-step.constants';

const PENDING_ROUTE = '/pending';

@Injectable({ providedIn: 'root' })
export class DataConversationRetentionService {
  private readonly http = inject(HttpClient);
  private readonly url = inject(KC_API_BASE) + KC_RETENTION_ROUTE;

  read(): Observable<ConversationRetention> {
    return this.http.get<ConversationRetention>(this.url);
  }

  set(days: number, context?: HttpContext): Observable<void> {
    return this.http.put<void>(this.url, { days }, { context });
  }

  takeBack(): Observable<void> {
    return this.http.delete<void>(this.url + PENDING_ROUTE);
  }
}
