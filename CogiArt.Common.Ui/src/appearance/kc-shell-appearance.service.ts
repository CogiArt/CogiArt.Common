// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Theme and language shared by the apps in the client shell (contract 2, marker property appearance). A value the shell posts is
 * only shown: the browser's copy takes it, so the next start shows it at once, and no server is written. A choice of the person is
 * reported as theirs; the value the app's server holds is offered once per document after "listen", as a start value. Without the
 * marker property (older client, plain browser) nothing happens. ThemeService and LanguageService are only reached when a value
 * arrives, so a window that never gets one needs neither. KcHandOverTargetService (bar), KcSectionJumpService (main window)
 * and KcPanelFrameComponent (chat panel) create it where the page listens, so an app wires nothing.
 * @param follows - This window listens to a shell that shares the appearance, so the shell's value wins over the server's
 * @param report - The person chose here
 * @param offerStored - Takes the stored values of a load; showStored(true) is called when they shall be shown after all, and
 *   showStored(false) at once when the shell already has its own
 * @param listenOnly - For the chat panel: it listens and shows, and never sends a value
 */
import { inject, Injectable, Injector } from '@angular/core';
import { KcShellBridgeService, KcShellMessageType, UiLanguage } from '../core';
import { KC_SHELL_APPEARANCE_PATH } from '../core/shell/kc-shell-bridge.constants';
import { LanguageService } from '../language';
import { THEME_OPTIONS, ThemeMode, ThemeService } from '../theme';
import { KC_SHELL_APPEARANCE_ANSWER_MS } from './kc-shell-appearance.constants';

@Injectable({ providedIn: 'root' })
export class KcShellAppearanceService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly injector = inject(Injector);
  private fromShell = false;
  private offered = false;
  private silent = false;

  constructor() {
    this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.APPEARANCE) this.show(message.theme, message.language);
    });
  }

  follows(): boolean {
    return this.bridge.sharesAppearance() && this.bridge.listening();
  }

  listenOnly(): void {
    if (!this.bridge.sharesAppearance()) return;
    this.silent = true;
    this.bridge.start();
  }

  report(theme: ThemeMode, language: UiLanguage): void {
    if (this.silent || !this.bridge.sharesAppearance()) return;
    this.fromShell = true;
    this.bridge.signal(this.address(theme, language, 'owner'));
  }

  offerStored(theme: ThemeMode | undefined, language: UiLanguage | undefined, showStored: (display: boolean) => void): void {
    if (this.fromShell) {
      showStored(false);
      return;
    }
    this.bridge.afterListen(() => {
      if (!this.fromShell && !this.offered && !this.silent && theme !== undefined && language !== undefined) {
        this.offered = true;
        this.bridge.signal(this.address(theme, language, 'stored'));
      }
      setTimeout(() => showStored(!this.fromShell), KC_SHELL_APPEARANCE_ANSWER_MS);
    });
  }

  private show(theme: string, language: string): void {
    if (!this.bridge.sharesAppearance()) return;
    const knownTheme = THEME_OPTIONS.find((option) => option.value === theme)?.value;
    const languages = this.injector.get(LanguageService);
    const knownLanguage = languages.supported(language);
    if (knownTheme === undefined && knownLanguage === undefined) return;
    this.fromShell = true;
    if (knownTheme !== undefined) this.injector.get(ThemeService).setTheme(knownTheme);
    if (knownLanguage !== undefined) languages.setLanguage(knownLanguage);
  }

  private address(theme: ThemeMode, language: UiLanguage, by: 'owner' | 'stored'): string {
    return `${KC_SHELL_APPEARANCE_PATH}?theme=${theme}&language=${language}&by=${by}`;
  }
}
