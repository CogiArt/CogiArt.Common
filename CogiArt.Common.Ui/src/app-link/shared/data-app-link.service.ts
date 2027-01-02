// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the AppLink routes below the app's API base (KC_API_BASE), through the app's HttpClient. Source side: list the
 * connected apps, create a one-time code with the chosen sections, add the shared settings to a connection or take them away, read,
 * give or take away its right to the shared sign-in or to details only for replacing them, revoke one.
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
import { appLinkCodeHost } from './app-link-code-host.helper';
import { KC_OWN_PROOF_ACTIONS } from '../../auth/own-proof/kc-own-proof-actions.constants';
import { ownProofContext } from '../../auth/own-proof/kc-own-proof-context.helper';
import { appLinkRightKey } from './app-link-right-keys.constants';
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable, tap } from 'rxjs';
import { KC_API_BASE, kcBackgroundContext, KcLinkedSourceService } from '../../core';
import { ABOUT_ME_LOOKS } from '../about-me-card/kc-about-me-card.constants';
import { AppLinkClientList } from './app-link-client-list.interface';
import { AppLinkCodeCreated } from './app-link-code-created.interface';
import { normalizeAppLinkClients, normalizeAppLinkPreview, normalizeAppLinkStatus } from './app-link-normalize.helper';
import { AppLinkPreview } from './app-link-preview.interface';
import { appLinkClientRoute, appLinkMaskingRoute, AppLinkRoutes, appLinkSharedSettingsRoute, appLinkSignInRoute } from './app-link-routes.constants';
import { AppLinkStatus } from './app-link-status.interface';

const SIGN_IN_RIGHT = 'sign-in';
const RIGHTS_NOTE_KEY = 'app-link.clients.rights-note';

@Injectable({ providedIn: 'root' })
export class DataAppLinkService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);
  private readonly linkedSource = inject(KcLinkedSourceService);

  clients(): Observable<AppLinkClientList> {
    return this.http.get<unknown>(this.url(AppLinkRoutes.CLIENTS)).pipe(map(normalizeAppLinkClients));
  }

  createCode(sections: readonly string[], signIn = false, appKind = '', appName = ''): Observable<AppLinkCodeCreated> {
    const rights = signIn ? [...sections, SIGN_IN_RIGHT] : sections;
    const action = appKind ? KC_OWN_PROOF_ACTIONS.appCodeAboutMe : KC_OWN_PROOF_ACTIONS.appCode;
    const context = ownProofContext(action, appName, [...rights.map(appLinkRightKey), RIGHTS_NOTE_KEY]);
    const body = { sections, ...(signIn ? { signIn } : {}), ...(appKind ? { appKind } : {}) };
    return this.http.post<AppLinkCodeCreated>(this.url(AppLinkRoutes.CODES), body, { context });
  }

  shareSettings(clientId: string, appName = ''): Observable<void> {
    return this.http.post<void>(this.url(appLinkSharedSettingsRoute(clientId)), null, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.appShare, appName) });
  }

  stopSharingSettings(clientId: string): Observable<void> {
    return this.http.delete<void>(this.url(appLinkSharedSettingsRoute(clientId)));
  }

  /** @param kinds - The details the proof names: those the owner saw at the tick, of which the server allows exactly these or refuses, or those taken back */
  setMasking(clientId: string, allowed: boolean, kinds: readonly string[], appName = ''): Observable<void> {
    const url = this.url(appLinkMaskingRoute(clientId));
    const lines = ABOUT_ME_LOOKS.filter((look) => kinds.includes(look.key)).map((look) => look.labelKey);
    if (!allowed) return this.http.delete<void>(url, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.appMaskStop, appName, lines) });
    return this.http.post<void>(url, { kinds }, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.appMask, appName, lines) });
  }

  signIn(clientId: string): Observable<boolean | null> {
    return this.http
      .get<{ readonly allowed?: unknown } | null>(this.url(appLinkSignInRoute(clientId)))
      .pipe(map((answer) => (typeof answer?.allowed === 'boolean' ? answer.allowed : null)));
  }

  setSignIn(clientId: string, allowed: boolean, appName = ''): Observable<void> {
    const url = this.url(appLinkSignInRoute(clientId));
    return allowed ? this.http.put<void>(url, null, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.appSignIn, appName) }) : this.http.delete<void>(url);
  }

  revoke(clientId: string, appName = ''): Observable<void> {
    return this.http.delete<void>(this.url(appLinkClientRoute(clientId)), { context: ownProofContext(KC_OWN_PROOF_ACTIONS.appRevoke, appName) });
  }

  status(): Observable<AppLinkStatus> {
    return this.readStatus(this.http.get<unknown>(this.url(AppLinkRoutes.SOURCE)));
  }

  connect(code: string): Observable<AppLinkStatus> {
    return this.readStatus(this.http.post<unknown>(this.url(AppLinkRoutes.SOURCE), { code }, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.sourceConnect, { target: '', host: appLinkCodeHost(code) }) }));
  }

  preview(): Observable<AppLinkPreview> {
    return this.http.get<unknown>(this.url(AppLinkRoutes.PREVIEW)).pipe(map(normalizeAppLinkPreview));
  }

  apply(contentTag: string): Observable<AppLinkStatus> {
    return this.readStatus(this.http.post<unknown>(this.url(AppLinkRoutes.APPLY), { contentTag }, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.sourceApply) }));
  }

  answerDefault(modelId: string, provider: string, host: string, adopt: boolean): Observable<AppLinkStatus> {
    return this.readStatus(this.http.post<unknown>(this.url(AppLinkRoutes.DEFAULT), { modelId, provider, host, adopt }));
  }

  confirmHost(providerId: string, host: string, name: string): Observable<AppLinkStatus> {
    const context = ownProofContext(KC_OWN_PROOF_ACTIONS.sourceConfirmHost, { target: name, host });
    return this.readStatus(this.http.post<unknown>(this.url(AppLinkRoutes.CONFIRM_HOST), { providerId, host }, { context }));
  }

  refresh(background = false): Observable<AppLinkStatus> {
    return this.readStatus(this.http.post<unknown>(this.url(AppLinkRoutes.REFRESH), null, { context: kcBackgroundContext(background) }));
  }

  disconnect(): Observable<boolean> {
    return this.http
      .delete<{ readonly stillListedAtSource?: unknown } | null>(this.url(AppLinkRoutes.SOURCE))
      .pipe(
        map((answer) => answer?.stillListedAtSource === true),
        tap(() => this.linkedSource.set(null)),
      );
  }

  private readStatus(call: Observable<unknown>): Observable<AppLinkStatus> {
    return call.pipe(
      map(normalizeAppLinkStatus),
      tap(({ state, sourceName, sourceAddress }) => {
        const linked = state === 'Active' || state === 'Revoked';
        this.linkedSource.set(linked && sourceName !== null ? { name: sourceName, address: sourceAddress } : null);
      }),
    );
  }

  private url(route: string): string {
    return `${this.apiBase}${route}`;
  }
}
