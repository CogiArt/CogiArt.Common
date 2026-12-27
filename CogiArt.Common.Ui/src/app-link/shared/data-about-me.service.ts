// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the about-me routes below the app's API base: read every kind with its rows, keep one entry (an empty value
 * deletes it), delete all.
 * @param entry - The kind, what the person typed and, for one row of several, its id
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE } from '../../core';
import { AboutMeEntry } from './about-me-entry.interface';
import { AboutMe } from './about-me.interface';

const ABOUT_ME_ROUTE = '/about-me';

@Injectable({ providedIn: 'root' })
export class DataAboutMeService {
  private readonly http = inject(HttpClient);
  private readonly url = inject(KC_API_BASE) + ABOUT_ME_ROUTE;

  read(): Observable<AboutMe> {
    return this.http.get<AboutMe>(this.url);
  }

  save(entry: AboutMeEntry): Observable<void> {
    return this.http.put<void>(this.url, entry);
  }

  deleteAll(): Observable<void> {
    return this.http.delete<void>(this.url);
  }
}
