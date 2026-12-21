// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the owner's display preferences on the server, below the app's API base (KC_API_BASE): get reads the stored
 * theme and UI language (null while one was not stored), updateTheme and updateLanguage each write their own value alone.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE } from '../core';
import { OwnerPreferences } from './owner-preferences.interface';
import { PreferenceRoutes } from './preference-routes.constants';
import { UpdateLanguageRequest } from './update-language-request.interface';
import { UpdateThemeRequest } from './update-theme-request.interface';

@Injectable({ providedIn: 'root' })
export class DataPreferencesService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  get(): Observable<OwnerPreferences> {
    return this.http.get<OwnerPreferences>(`${this.apiBase}${PreferenceRoutes.PREFERENCES}`);
  }

  updateTheme(body: UpdateThemeRequest): Observable<void> {
    return this.http.put<void>(`${this.apiBase}${PreferenceRoutes.THEME}`, body);
  }

  updateLanguage(body: UpdateLanguageRequest): Observable<void> {
    return this.http.put<void>(`${this.apiBase}${PreferenceRoutes.LANGUAGE}`, body);
  }
}
