// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Asks the app's own server for the other apps of the shared sign-in, through the HttpClient and so through the app's interceptors.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { KC_API_BASE } from '../../core/kc-tokens';
import { KcAppList } from './kc-app-list.interface';
import { KC_APPS_ROUTE } from './kc-app-switcher.constants';
import { parseKcAppEntries, parseKcFrameOrigin } from './parse-kc-app-entries.helper';

@Injectable({ providedIn: 'root' })
export class DataAppSwitcherService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  apps(): Observable<KcAppList> {
    return this.http
      .get<unknown>(`${this.apiBase}${KC_APPS_ROUTE}`)
      .pipe(map((answer) => ({ entries: parseKcAppEntries(answer), frame: parseKcFrameOrigin(answer) })));
  }
}
