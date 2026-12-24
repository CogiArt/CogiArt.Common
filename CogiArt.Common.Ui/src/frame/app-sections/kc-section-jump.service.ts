// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The jumps the client shell asks this page to make. It keeps the latest one until the page with the section outline takes it,
 * and goes to that page; unsaved input on another page keeps this page and is said with a toast, or, without KC_NOTIFIER, kept in
 * refused for the section outline to show until the next navigation. The section may be the own
 * role (the shell's settings command while the window stands elsewhere) and is handled like any other. The chat panel passes every
 * such jump over, so it never leaves the conversation. An app calls start once in
 * its main window, not in the bar, so that the shell can reach a window that never showed settings or profile.
 * @param pending - The jump that waits for its page, or null
 * @param refused - The i18n key of a refused jump that no toast said, or null
 * @param take - The page shows this jump now
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';
import { KC_NOTIFIER, KcShellBridgeService, KcShellMessage, KcShellMessageType } from '../../core';
import { KC_SHELL_ITEM_PAGE } from '../../core/shell/kc-shell-item.constants';
import { KC_SHELL_PANEL_PATH } from '../../core/shell/kc-shell.constants';
import { KcShellAppearanceService } from '../../appearance/kc-shell-appearance.service';
import { injectKcUnsavedState } from '../leave-guard/kc-inject-unsaved-state.helper';
import { KcSectionJump } from './kc-section-jump.interface';
import { KC_SECTIONS_CONFIG } from './kc-sections-config.token';
import { KC_SECTION_ALL_APPS, KC_SECTION_DEFAULT_PATHS } from './kc-sections.constants';

const QUERY_OR_FRAGMENT = /[?#]/;

@Injectable({ providedIn: 'root' })
export class KcSectionJumpService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly router = inject(Router);
  private readonly appearance = inject(KcShellAppearanceService);
  private readonly config = inject(KC_SECTIONS_CONFIG);
  private readonly unsavedState = injectKcUnsavedState();
  private readonly notifier = inject(KC_NOTIFIER, { optional: true });
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly waiting = signal<KcSectionJump | null>(null);

  private readonly refusal = signal<string | null>(null);

  readonly pending = this.waiting.asReadonly();
  readonly refused = this.refusal.asReadonly();

  constructor() {
    this.bridge.onMessage((message) => {
      if (message.type !== KcShellMessageType.OPEN) return;
      // The last jump wins, also between a section and an entry.
      if (message.page === KC_SHELL_ITEM_PAGE) this.waiting.set(null);
      else this.receive(message);
    });
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.dismissRefused());
  }

  start(): void {
    this.bridge.start();
  }

  take(jump: KcSectionJump): void {
    this.waiting.update((current) => (current === jump ? null : current));
  }

  dismissRefused(): void {
    this.refusal.set(null);
  }

  private receive({ page, section, top }: Extract<KcShellMessage, { type: 'open'; top: number }>): void {
    if (this.view?.location?.pathname === KC_SHELL_PANEL_PATH) return;
    this.refusal.set(null);
    this.waiting.set({ page, section: section ?? KC_SECTION_ALL_APPS, top: Math.min(Math.max(top, 0), this.view?.innerHeight ?? 0) });
    const path = this.config.paths?.[page] ?? KC_SECTION_DEFAULT_PATHS[page];
    if (this.router.url.split(QUERY_OR_FRAGMENT)[0] === path) return;
    const unsaved = this.unsavedState();
    if (unsaved !== null) {
      this.waiting.set(null);
      const textKey = unsaved === 'once' ? 'frame.sections-unsaved-once' : 'frame.sections-unsaved';
      if (this.notifier === null) this.refusal.set(textKey);
      else this.notifier.error(textKey);
      return;
    }
    void this.router.navigateByUrl(path);
  }
}
