// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the name list of the speech recognition: read the built-in and the own entries, add an entry, change one and
 * delete one, below the app's API base. Every write is sent once, with no retry; headers the app needs (a request guard, a
 * session) come from the app's HttpClient interceptors.
 * @param body - The name and its mishearings
 * @param id - The id of an own entry
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE } from '../../core';
import { SpeechGlossary } from './speech-glossary.interface';
import { SpeechGlossaryEntry } from './speech-glossary-entry.interface';
import { SpeechGlossaryEntryRequest } from './speech-glossary-entry-request.interface';
import { SpeechRoutes } from './speech-routes.constants';

@Injectable({ providedIn: 'root' })
export class DataSpeechGlossaryService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  list(): Observable<SpeechGlossary> {
    return this.http.get<SpeechGlossary>(this.url());
  }

  add(body: SpeechGlossaryEntryRequest): Observable<SpeechGlossaryEntry> {
    return this.http.post<SpeechGlossaryEntry>(this.url(), body);
  }

  update(id: string, body: SpeechGlossaryEntryRequest): Observable<void> {
    return this.http.put<void>(this.url(id), body);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(this.url(id));
  }

  private url(id?: string): string {
    const list = `${this.apiBase}${SpeechRoutes.GLOSSARY}`;
    return id === undefined ? list : `${list}/${encodeURIComponent(id)}`;
  }
}
