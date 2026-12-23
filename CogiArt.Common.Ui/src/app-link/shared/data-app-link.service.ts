// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the AppLink routes below the app's API base (KC_API_BASE), through the app's HttpClient. Source side: list the
 * connected apps, create a one-time code with the chosen sections, add the shared settings to a connection or take them away, read,
 * give or take away its right to the shared sign-in, revoke one.
 * Linked side: status, connect with the code (only in the body), preview, apply the previewed content, answer the question about the
 * default model, check now, disconnect (true when the source could not be told and still lists this app). Every write is sent once, with no retry.
 * @param background - True for a check nobody asked for with a click (start, focus, a card opening)
 * @param code - The link code the owner pasted
 * @param sections - The rights of the new link
 * @param modelId - The offered default model the question was about
 * @param adopt - True takes it, false keeps the local one
 * @param contentTag - The tag of the preview the owner confirmed
 * @param clientId - The id of a connected app
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { KC_API_BASE, kcBackgroundContext } from '../../core';
import { AppLinkClientList } from './app-link-client-list.interface';
import { AppLinkCodeCreated } from './app-link-code-created.interface';
import { normalizeAppLinkClients, normalizeAppLinkPreview, normalizeAppLinkStatus } from './app-link-normalize.helper';
import { AppLinkPreview } from './app-link-preview.interface';
import { appLinkClientRoute, AppLinkRoutes, appLinkSharedSettingsRoute, appLinkSignInRoute } from './app-link-routes.constants';
import { AppLinkStatus } from './app-link-status.interface';

@Injectable({ providedIn: 'root' })
export class DataAppLinkService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  clients(): Observable<AppLinkClientList> {
    return this.http.get<unknown>(this.url(AppLinkRoutes.CLIENTS)).pipe(map(normalizeAppLinkClients));
  }

  createCode(sections: readonly string[]): Observable<AppLinkCodeCreated> {
    return this.http.post<AppLinkCodeCreated>(this.url(AppLinkRoutes.CODES), { sections });
  }

  shareSettings(clientId: string): Observable<void> {
    return this.http.post<void>(this.url(appLinkSharedSettingsRoute(clientId)), null);
  }

  stopSharingSettings(clientId: string): Observable<void> {
    return this.http.delete<void>(this.url(appLinkSharedSettingsRoute(clientId)));
  }

  signIn(clientId: string): Observable<boolean | null> {
    return this.http
      .get<{ readonly allowed?: unknown } | null>(this.url(appLinkSignInRoute(clientId)))
      .pipe(map((answer) => (typeof answer?.allowed === 'boolean' ? answer.allowed : null)));
  }

  setSignIn(clientId: string, allowed: boolean): Observable<void> {
    const url = this.url(appLinkSignInRoute(clientId));
    return allowed ? this.http.put<void>(url, null) : this.http.delete<void>(url);
  }

  revoke(clientId: string): Observable<void> {
    return this.http.delete<void>(this.url(appLinkClientRoute(clientId)));
  }

  status(): Observable<AppLinkStatus> {
    return this.http.get<unknown>(this.url(AppLinkRoutes.SOURCE)).pipe(map(normalizeAppLinkStatus));
  }

  connect(code: string): Observable<AppLinkStatus> {
    return this.http.post<unknown>(this.url(AppLinkRoutes.SOURCE), { code }).pipe(map(normalizeAppLinkStatus));
  }

  preview(): Observable<AppLinkPreview> {
    return this.http.get<unknown>(this.url(AppLinkRoutes.PREVIEW)).pipe(map(normalizeAppLinkPreview));
  }

  apply(contentTag: string): Observable<AppLinkStatus> {
    return this.http.post<unknown>(this.url(AppLinkRoutes.APPLY), { contentTag }).pipe(map(normalizeAppLinkStatus));
  }

  answerDefault(modelId: string, adopt: boolean): Observable<AppLinkStatus> {
    return this.http.post<unknown>(this.url(AppLinkRoutes.DEFAULT), { modelId, adopt }).pipe(map(normalizeAppLinkStatus));
  }

  refresh(background = false): Observable<AppLinkStatus> {
    return this.http
      .post<unknown>(this.url(AppLinkRoutes.REFRESH), null, { context: kcBackgroundContext(background) })
      .pipe(map(normalizeAppLinkStatus));
  }

  disconnect(): Observable<boolean> {
    return this.http
      .delete<{ readonly stillListedAtSource?: unknown } | null>(this.url(AppLinkRoutes.SOURCE))
      .pipe(map((answer) => answer?.stillListedAtSource === true));
  }

  private url(route: string): string {
    return `${this.apiBase}${route}`;
  }
}
