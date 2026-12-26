// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps the colour theme and the UI language in step with the server (owner decision 2026-12-13): the server holds the owner's values,
 * so they follow the owner on every device, and the browser keeps a copy so that the sign-in page already shows them. load runs when
 * the signed-in frame opens: a value the server holds wins and refreshes the copy; a value it does not hold yet is sent from the copy,
 * so a first sign-in changes nothing visible; a value the UI does not know (stored by a newer version, or a language this app does not offer) is neither shown nor
 * overwritten, unless the owner's last write of it failed and is sent again. changeTheme and changeLanguage apply a choice at once and queue its write. Each value has one PreferenceWriteQueue that
 * lives as long as the app, so its writes run one after the other and leaving a page never cancels one. A load answer is not taken
 * over for a value whose write waits, was under way when the load's request left or was chosen after it, and only the answer of the latest load counts
 * (an earlier one that answers later is older); a value whose last write failed is sent again
 * by the next load instead of being replaced by the server's older value. The queues keep their state across a sign-out, which is
 * right for the one owner of an installation; several members per installation would need a reset at the sign-out.
 * A failed load or write is shown through the app's notifier (KC_NOTIFIER) with the i18n key of its error text, and failures emits the
 * same key.
 * Inside a client shell that shares the appearance (KcShellAppearanceService) a choice is also reported to the shell, and a loaded
 * value only shows while the shell has none of its own; nothing is then written that the owner did not choose here.
 * A refused write goes back to what was shown before and is not sent again; a restricted session and an unreachable server are named as the reason.
 * A 401 shows and emits nothing, because the sign-in page takes over, and so does a failure the app handles itself
 * (KC_ERROR_HANDLED_BY_APP). The app does not wire failures to its notifier itself.
 * Inside a page shared by several apps (KC_FOLLOWS_PAGE) that page's own values hold, and
 * they are passed on to the app's own server, now and at every change, so what the app shows in a window of its own looks and speaks
 * the same; a failure of that is silent, the next load tries again.
 * @param failures - The i18n keys of failed loads and writes, for an app that wants to observe them in addition
 * @param load - Reads the stored values, takes them over or queues the missing ones
 * @param changeTheme - Applies the given theme and queues its write
 * @param changeLanguage - Applies the given UI language and queues its write
 */
import { effect, inject, Injectable, signal, untracked } from '@angular/core';
import { Observable, Subject } from 'rxjs';
import { errorKeyFor, HttpStatus, injectErrorHandledByApp, KC_NOTIFIER, KcShellBridgeService, KcShellMessageType, statusOf, UiLanguage } from '../core';
import { KC_FOLLOWS_PAGE } from '../core/page-appearance/kc-follows-page.token';
import { KcSessionEndService } from '../core/session/kc-session-end.service';
import { LanguageService } from '../language';
import { THEME_OPTIONS, ThemeMode, ThemeService } from '../theme';
import { DataPreferencesService } from './data-preferences.service';
import { OwnerPreferences } from './owner-preferences.interface';
import { KcShellAppearanceService } from './kc-shell-appearance.service';
import { PreferenceWriteQueue } from './preference-write-queue';

const LOAD_ERROR_KEY = 'profile.settings.preferences-load-error';
const SAVE_ERROR_KEY = 'profile.settings.preferences-save-error';
const REFUSALS: readonly number[] = [HttpStatus.RECOVERY_RESTRICTED, HttpStatus.BAD_REQUEST, HttpStatus.FORBIDDEN];
const isRefusal = (error: unknown): boolean => REFUSALS.includes(statusOf(error));

@Injectable({ providedIn: 'root' })
export class PreferenceSyncService {
  private readonly api = inject(DataPreferencesService);
  private readonly themeService = inject(ThemeService);
  private readonly languageService = inject(LanguageService);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly shared = inject(KcShellAppearanceService);
  private readonly handledByApp = injectErrorHandledByApp();
  private readonly failureKeys = new Subject<string>();
  private readonly follows = inject(KC_FOLLOWS_PAGE);
  private readonly mirrored = signal<OwnerPreferences | null>(null);
  private loads = 0;
  private readonly themeWrites = new PreferenceWriteQueue<ThemeMode>(
    (theme) => this.api.updateTheme({ theme }),
    (error) => this.report(error, SAVE_ERROR_KEY),
    isRefusal,
    (theme) => {
      this.themeService.setTheme(theme);
      this.reportChoice();
    },
  );
  private readonly languageWrites = new PreferenceWriteQueue<UiLanguage>(
    (language) => this.api.updateLanguage({ language }),
    (error) => this.report(error, SAVE_ERROR_KEY),
    isRefusal,
    (language) => {
      this.languageService.setLanguage(language);
      this.reportChoice();
    },
  );

  readonly failures: Observable<string> = this.failureKeys.asObservable();

  constructor() {
    inject(KcSessionEndService).ended.subscribe(() => this.forgetSession());
    inject(KcShellBridgeService).onMessage((message) => {
      if (message.type === KcShellMessageType.SIGNED_OUT) this.forgetSession();
    });
    if (this.follows) {
      effect(() => {
        const stored = this.mirrored();
        const theme = this.themeService.theme();
        const language = this.languageService.language();
        if (stored) untracked(() => this.mirror(stored, theme, language));
      });
    }
  }

  private forgetSession(): void {
    this.mirrored.set(null);
    this.themeWrites.forgetSession();
    this.languageWrites.forgetSession();
  }

  load(): void {
    if (this.follows) {
      this.api.get().subscribe({ next: (stored) => this.mirrored.set(stored), error: () => undefined });
      return;
    }
    const load = ++this.loads;
    const themeMark = this.themeWrites.markLoad();
    const languageMark = this.languageWrites.markLoad();
    this.api.get().subscribe({
      next: (stored) => {
        if (load === this.loads) this.reconcile(stored, themeMark, languageMark);
      },
      error: (error: unknown) => {
        if (load === this.loads) this.report(error, LOAD_ERROR_KEY);
      },
    });
  }

  changeTheme(theme: ThemeMode): void {
    const before = this.themeService.theme();
    this.themeService.setTheme(theme);
    this.themeWrites.enqueue(theme, before);
    this.reportChoice();
  }

  changeLanguage(language: UiLanguage): void {
    const before = this.languageService.language();
    this.languageService.setLanguage(language);
    this.languageWrites.enqueue(language, before);
    this.reportChoice();
  }

  private mirror(stored: OwnerPreferences, theme: ThemeMode, language: UiLanguage): void {
    if (stored.theme === theme && stored.language === language) return;
    this.mirrored.set({ ...stored, theme, language });
    if (stored.theme !== theme) this.api.updateTheme({ theme }).subscribe({ error: () => undefined });
    if (stored.language !== language) this.api.updateLanguage({ language }).subscribe({ error: () => undefined });
  }

  private reportChoice(): void {
    this.shared.report(this.themeService.theme(), this.languageService.language());
  }

  private reconcile(stored: OwnerPreferences, themeMark: number | null, languageMark: number | null): void {
    const theme = THEME_OPTIONS.find((option) => option.value === stored.theme)?.value;
    const language = this.languageService.supported(stored.language);
    const adopt = (display: boolean, shared: boolean): void => {
      this.themeWrites.adopt(themeMark, stored.theme, theme, this.themeService.theme(), (value) => {
        if (display) this.themeService.setTheme(value);
      }, shared);
      this.languageWrites.adopt(languageMark, stored.language, language, this.languageService.language(), (value) => {
        if (display) this.languageService.setLanguage(value);
      }, shared);
    };
    if (this.shared.follows()) this.shared.offerStored(theme, language, (display) => adopt(display, true));
    else adopt(true, false);
  }

  private report(error: unknown, key: string): void {
    if (statusOf(error) === HttpStatus.UNAUTHORIZED || this.handledByApp(error)) return;
    const status = statusOf(error);
    const shown = status === HttpStatus.RECOVERY_RESTRICTED || status === HttpStatus.UNREACHABLE ? errorKeyFor(status, {}) : key;
    this.notifier.error(shown);
    this.failureKeys.next(shown);
  }
}
