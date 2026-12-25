// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads the page again after an update, so a window that stays open for days does not keep the old version. When the page is shown
 * or gets the focus, and every five minutes while shown, it reads its own index document past the cache and compares the name of
 * the main script with the one it runs. It loads the same address again only when that name is another one, the new script
 * answers and nothing would be lost: no changed field or editable text, no open dialog, nothing held in KcPageHoldService or
 * KcUnsavedInputService (a pending request of HttpClient is held by kcPageHoldInterceptor) and no message of the client shell a moment ago. Otherwise it waits for the next
 * occasion. A found name is loaded once by itself in a window, so a server that keeps answering with it never makes a loop.
 * A check that fails says nothing. start does nothing in a document without a main script.
 */
import { DOCUMENT } from '@angular/common';
import { DestroyRef, inject, Injectable, NgZone } from '@angular/core';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { KcKeepPageService } from '../shell/kc-keep-page.service';
import { KcShellBridgeService } from '../shell/kc-shell-bridge.service';
import { KcShellMessageType } from '../shell/kc-shell-message.constants';
import { KcShellMessage } from '../shell/kc-shell-message.type';
import { KcUnsavedInputService } from '../unsaved-input/kc-unsaved-input.service';
import { kcMainScriptUrl } from './kc-main-script-url.helper';
import { KcPageHoldService } from './kc-page-hold.service';
import { kcPageShowsWork } from './kc-page-shows-work.helper';
import { KC_PAGE_UPDATE_FETCH_OPTIONS, KC_PAGE_UPDATE_INTERVAL_MS, KC_PAGE_UPDATE_QUIET_MS, KC_PAGE_UPDATE_TRIED_KEY } from './kc-page-update.constants';

const VISIBILITY_EVENT = 'visibilitychange';
const FOCUS_EVENT = 'focus';
const HIDDEN_STATE: DocumentVisibilityState = 'hidden';
const SETTLED_MESSAGES: ReadonlySet<KcShellMessage['type']> = new Set<KcShellMessage['type']>([KcShellMessageType.ROLES, KcShellMessageType.APPEARANCE]);

@Injectable({ providedIn: 'root' })
export class KcPageUpdateService {
  private readonly document = inject(DOCUMENT);
  private readonly zone = inject(NgZone);
  private readonly destroyRef = inject(DestroyRef);
  private readonly bridge = inject(KcShellBridgeService);
  private readonly keptPage = inject(KcKeepPageService);
  private readonly unsaved = inject(KcUnsavedInputService);
  private readonly holds = inject(KcPageHoldService);
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private running: string | null = null;
  private checking = false;
  private quietUntil = 0;

  start(): void {
    const view = this.document.defaultView;
    const loaded = kcMainScriptUrl(this.document, this.document.baseURI);
    if (this.running !== null || view === null || loaded === null) return;
    this.running = loaded.pathname;
    const check = (): void => void this.check(view);
    const leaveShell = this.bridge.onMessage((message) => {
      if (!SETTLED_MESSAGES.has(message.type)) this.quietUntil = Date.now() + KC_PAGE_UPDATE_QUIET_MS;
    });
    this.zone.runOutsideAngular(() => {
      this.document.addEventListener(VISIBILITY_EVENT, check);
      view.addEventListener(FOCUS_EVENT, check);
      const timer = setInterval(check, KC_PAGE_UPDATE_INTERVAL_MS);
      this.destroyRef.onDestroy(() => {
        clearInterval(timer);
        this.document.removeEventListener(VISIBILITY_EVENT, check);
        view.removeEventListener(FOCUS_EVENT, check);
        leaveShell();
      });
    });
  }

  private async check(view: Window & typeof globalThis): Promise<void> {
    if (this.checking || this.document.visibilityState === HIDDEN_STATE) return;
    this.checking = true;
    try {
      const found = await this.newerScript(view);
      if (found === null || !(await view.fetch(found.href, KC_PAGE_UPDATE_FETCH_OPTIONS)).ok) return;
      this.reload(view, found.pathname);
    } catch {
      return;
    } finally {
      this.checking = false;
    }
  }

  private async newerScript(view: Window & typeof globalThis): Promise<URL | null> {
    const index = new URL(this.document.baseURI);
    if (index.origin !== view.location.origin) return null;
    const answer = await view.fetch(index.href, KC_PAGE_UPDATE_FETCH_OPTIONS);
    if (!answer.ok || new URL(answer.url).origin !== index.origin) return null;
    const served = new view.DOMParser().parseFromString(await answer.text(), 'text/html');
    const found = kcMainScriptUrl(served, index.href);
    return found === null || found.origin !== index.origin || found.pathname === this.running ? null : found;
  }

  private reload(view: Window & typeof globalThis, found: string): void {
    const tried = (view.sessionStorage.getItem(KC_PAGE_UPDATE_TRIED_KEY) ?? '').split('\n');
    if (tried.includes(found) || this.document.visibilityState === HIDDEN_STATE || this.wouldLose()) return;
    view.sessionStorage.setItem(KC_PAGE_UPDATE_TRIED_KEY, [...tried, found].join('\n'));
    this.keptPage.run(() => view.location.reload());
  }

  private wouldLose(): boolean {
    return Date.now() < this.quietUntil || this.holds.held() || this.unsaved.state() !== null || this.outside?.othersUnsaved() === true || kcPageShowsWork(this.document);
  }
}
