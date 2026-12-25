// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Asks the app's own server for the other apps of the shared sign-in, through the HttpClient and so through the app's interceptors.
 * The house asks for the apps connected to it instead.
 */
import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { KC_API_BASE } from '../../core/kc-tokens';
import { KcAppEntry } from './kc-app-entry.interface';
import { KC_APPS_ROUTE, KC_HOUSE_APPS_ROUTE } from './kc-app-switcher.constants';
import { parseKcHouseAppEntries } from './parse-kc-house-app-entries.helper';
import { parseKcAppEntries } from './parse-kc-app-entries.helper';

@Injectable({ providedIn: 'root' })
export class DataAppSwitcherService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);
  private readonly pageOrigin = inject(DOCUMENT).defaultView?.location?.origin;

  apps(): Observable<readonly KcAppEntry[]> {
    return this.http.get<unknown>(`${this.apiBase}${KC_APPS_ROUTE}`).pipe(map(parseKcAppEntries));
  }

  houseApps(): Observable<readonly KcAppEntry[]> {
    return this.http
      .get<unknown>(`${this.apiBase}${KC_HOUSE_APPS_ROUTE}`)
      .pipe(map((answer) => parseKcHouseAppEntries(answer, this.pageOrigin)));
  }
}
