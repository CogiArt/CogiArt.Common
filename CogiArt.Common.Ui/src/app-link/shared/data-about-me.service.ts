// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the about-me routes below the app's API base: read every field with its limit, keep one field (an empty value
 * deletes it), delete all.
 * @param key - The key of a field as the server names it
 * @param value - What the person typed
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE } from '../../core';
import { AboutMe } from './about-me.interface';

const ABOUT_ME_ROUTE = '/about-me';

@Injectable({ providedIn: 'root' })
export class DataAboutMeService {
  private readonly http = inject(HttpClient);
  private readonly url = inject(KC_API_BASE) + ABOUT_ME_ROUTE;

  read(): Observable<AboutMe> {
    return this.http.get<AboutMe>(this.url);
  }

  save(key: string, value: string): Observable<void> {
    return this.http.put<void>(this.url, { key, value });
  }

  deleteAll(): Observable<void> {
    return this.http.delete<void>(this.url);
  }
}
