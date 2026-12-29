// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the conversation retention routes below the app's API base: read the setting, set it, take a waiting value back.
 * @param days - One of the choices the server offers
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE } from '../../core';
import { ConversationRetention } from './conversation-retention.interface';

const RETENTION_ROUTE = '/conversation-retention';
const PENDING_ROUTE = '/pending';

@Injectable({ providedIn: 'root' })
export class DataConversationRetentionService {
  private readonly http = inject(HttpClient);
  private readonly url = inject(KC_API_BASE) + RETENTION_ROUTE;

  read(): Observable<ConversationRetention> {
    return this.http.get<ConversationRetention>(this.url);
  }

  set(days: number): Observable<void> {
    return this.http.put<void>(this.url, { days });
  }

  takeBack(): Observable<void> {
    return this.http.delete<void>(this.url + PENDING_ROUTE);
  }
}
