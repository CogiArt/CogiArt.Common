// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A jump to one entry of an app, in both directions. A page asks the shell for an entry of another app; only where the shell marker
 * says openItem, otherwise the app offers a normal link or nothing. An app that shows entries registers in its main window how it
 * builds an address from an identifier; the shell gets nothing else in and gives nothing else on. The app checks itself that the
 * owner may see the entry. Unsaved input keeps the page, as for a jump to a section. An entry that arrives while nobody is signed in
 * is shown after the next navigation made signed in; the last jump wins. A jump the shell reports as failed is said
 * through KC_NOTIFIER, so it shows on any page. In the chat panel, which has no toast, only the marker property openItemFromPanel
 * counts, the shell is told first that the page listens (and never an appearance), the same jump asked twice within a moment is sent
 * once, and a failure is kept in KcShellNoticeService until the next jump or until the page is hidden. A not-front on a hidden
 * panel is passed over: the jump before it has already brought the other app up.
 * @param role - The app the entry belongs to
 * @param item - The identifier of the entry, a GUID in lower-case hex
 * @param address - Builds the app's own address of the entry
 * @param options - Says whether somebody is signed in
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';
import { KC_NOTIFIER, KcShellBridgeService, KcShellMessageType, KcShellNoticeService, KcShellRoleName } from '../../core';
import { KC_SECTION_OPEN_PATH, KC_SECTION_OPEN_PAGE_PARAM, KC_SECTION_OPEN_ROLE_PARAM, KC_SHELL_PANEL_PATH } from '../../core/shell/kc-shell.constants';
import { KC_SHELL_ITEM_PAGE, KC_SHELL_ITEM_PARAM, KC_SHELL_ITEM_PATTERN } from '../../core/shell/kc-shell-item.constants';
import { KcShellAppearanceService } from '../../appearance/kc-shell-appearance.service';
import { KcSectionJumpService } from '../app-sections/kc-section-jump.service';
import { injectKcUnsavedState } from '../leave-guard/kc-inject-unsaved-state.helper';
import { KcItemJumpOptions } from './kc-item-jump-options.interface';

/** Long enough for a double click and the wait before the request goes out, short enough to never be noticed. */
const PANEL_REPEAT_HOLD_MS = 1000;
const NOT_FRONT_REASON = 'not-front';

@Injectable({ providedIn: 'root' })
export class KcItemJumpService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly router = inject(Router);
  private readonly sections = inject(KcSectionJumpService);
  private readonly unsavedState = injectKcUnsavedState();
  private readonly notifier = inject(KC_NOTIFIER, { optional: true });
  private readonly notice = inject(KcShellNoticeService);
  private readonly appearance = inject(KcShellAppearanceService);
  private readonly document = inject(DOCUMENT);
  private readonly view = this.document.defaultView;
  private sent: { path: string; at: number } | null = null;
  private target: { address: (item: string) => string; signedIn: () => boolean } | null = null;
  private waiting: string | null = null;
  private asked: { role: KcShellRoleName; path: string } | null = null;

  constructor() {
    this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.OPEN) {
        // The last jump wins, also between an entry and a section.
        if (message.page === KC_SHELL_ITEM_PAGE) this.arrive(message.item);
        else this.waiting = null;
      }
      // A later jump elsewhere makes the answer that one's.
      if (message.type === KcShellMessageType.OPEN_RESULT && this.asked !== null && message.role === this.asked.role
        && this.bridge.lastOpenPath() === this.asked.path) {
        this.asked = null;
        this.sent = null;
        if (!this.inPanel()) this.notifier?.error('frame.item-jump-failed');
        else if (message.reason !== NOT_FRONT_REASON || this.document.visibilityState !== 'hidden') {
          this.notice.text.set('frame.item-jump-failed');
        }
      }
    });
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => {
        if (this.target?.signedIn()) this.show();
      });
  }

  offered(): boolean {
    return this.inPanel() ? this.bridge.opensItemsFromPanel() : this.bridge.opensItems();
  }

  /** @returns False when nothing was asked: the shell cannot, or the identifier has another form */
  jump(role: KcShellRoleName, item: string): boolean {
    if (!this.offered() || !KC_SHELL_ITEM_PATTERN.test(item)) return false;
    // Without it the shell's answer to a failed jump is not heard in an app that shows no entries itself.
    this.listen();
    // Role and identifier have fixed forms, so nothing needs encoding.
    const path = `${KC_SECTION_OPEN_PATH}?${KC_SECTION_OPEN_ROLE_PARAM}=${role}&${KC_SECTION_OPEN_PAGE_PARAM}=${KC_SHELL_ITEM_PAGE}&${KC_SHELL_ITEM_PARAM}=${item}`;
    if (this.inPanel()) this.signalFromPanel(role, path);
    else this.signal(role, path);
    return true;
  }

  receive(address: (item: string) => string, options: KcItemJumpOptions = {}): void {
    this.target = { address, signedIn: options.signedIn ?? (() => true) };
    this.listen();
    this.show();
  }

  private listen(): void {
    // The panel only listens: it must never send an appearance, also without the panel frame.
    if (this.inPanel()) this.appearance.listenOnly();
    this.sections.start();
  }

  private signalFromPanel(role: KcShellRoleName, path: string): void {
    const now = performance.now();
    if (this.sent?.path === path && now - this.sent.at < PANEL_REPEAT_HOLD_MS) return;
    this.sent = { path, at: now };
    this.notice.text.set(null);
    this.asked = { role, path };
    this.bridge.afterListen(() => this.bridge.signal(path));
  }

  private signal(role: KcShellRoleName, path: string): void {
    this.asked = { role, path };
    this.notice.text.set(null);
    this.bridge.signal(path);
  }

  private inPanel(): boolean {
    return this.view?.location?.pathname === KC_SHELL_PANEL_PATH;
  }

  private arrive(item: string): void {
    this.waiting = item;
    const unsaved = this.unsavedState();
    if (unsaved !== null && this.target !== null && this.router.url !== this.target.address(item)) {
      this.waiting = null;
      this.notifier?.error(unsaved === 'once' ? 'frame.sections-unsaved-once' : 'frame.sections-unsaved');
      return;
    }
    this.show();
  }

  private show(): void {
    const item = this.waiting;
    if (item === null || this.target === null) return;
    if (this.target.signedIn()) this.waiting = null;
    void this.router.navigateByUrl(this.target.address(item));
  }
}
