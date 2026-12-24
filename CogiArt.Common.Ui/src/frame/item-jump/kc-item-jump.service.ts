// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A jump to one entry of an app, in both directions. A page asks the shell for an entry of another app; only where the shell marker
 * says openItem, otherwise the app offers a normal link or nothing. An app that shows entries registers in its main window how it
 * builds an address from an identifier; the shell gets nothing else in and gives nothing else on. The app checks itself that the
 * owner may see the entry. Unsaved input keeps the page, as for a jump to a section. An entry that arrives while nobody is signed in
 * is shown after the next navigation made signed in; the last jump wins. A jump the shell reports as failed is said
 * through KC_NOTIFIER, so it shows on any page. In the chat panel, which has no toast, only the marker property openItemFromPanel
 * counts, the shell is told first that the page listens, and a failure is kept in KcShellNoticeService until the next jump.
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
import { KcSectionJumpService } from '../app-sections/kc-section-jump.service';
import { injectKcUnsavedState } from '../leave-guard/kc-inject-unsaved-state.helper';
import { KcItemJumpOptions } from './kc-item-jump-options.interface';

@Injectable({ providedIn: 'root' })
export class KcItemJumpService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly router = inject(Router);
  private readonly sections = inject(KcSectionJumpService);
  private readonly unsavedState = injectKcUnsavedState();
  private readonly notifier = inject(KC_NOTIFIER, { optional: true });
  private readonly notice = inject(KcShellNoticeService);
  private readonly view = inject(DOCUMENT).defaultView;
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
        if (this.inPanel()) this.notice.text.set('frame.item-jump-failed');
        else this.notifier?.error('frame.item-jump-failed');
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
    this.sections.start();
    // Role and identifier have fixed forms, so nothing needs encoding.
    const path = `${KC_SECTION_OPEN_PATH}?${KC_SECTION_OPEN_ROLE_PARAM}=${role}&${KC_SECTION_OPEN_PAGE_PARAM}=${KC_SHELL_ITEM_PAGE}&${KC_SHELL_ITEM_PARAM}=${item}`;
    this.asked = { role, path };
    this.notice.text.set(null);
    if (this.inPanel()) this.bridge.afterListen(() => this.bridge.signal(path));
    else this.bridge.signal(path);
    return true;
  }

  receive(address: (item: string) => string, options: KcItemJumpOptions = {}): void {
    this.target = { address, signedIn: options.signedIn ?? (() => true) };
    this.sections.start();
    this.show();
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
