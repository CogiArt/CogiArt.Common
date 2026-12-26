// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Applies the colour theme: the browser's copy of the owner's choice, else the system preference (dark or light); an unknown
 * stored value counts as no choice and nothing is written at start. The choice itself is stored on the server
 * (PreferenceSyncService), which refreshes the copy after the sign-in; the copy lets the sign-in page show the theme. Sets
 * data-theme on the html element, which color-themes.scss reads. The eight themes and their order are THEME_OPTIONS. A choice made
 * in another window of the app (the storage event of the copy) is applied the same way, a removed or unknown value like at start;
 * it is neither written back nor sent to the server.
 * Inside a page shared by several apps (KC_FOLLOWS_PAGE) the page's theme holds: it is followed, never set.
 * @param theme - The theme in use
 * @param mode - The theme to switch to with setTheme; it is stored as the owner's choice
 */
import { DestroyRef, DOCUMENT, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { KcFrontService } from '../frame/outside/kc-front.service';
import { PreferenceStorageService } from '../core';
import { KC_FOLLOWS_PAGE } from '../core/page-appearance/kc-follows-page.token';
import { kcWatchPageAttribute } from '../core/page-appearance/kc-watch-page-attribute.helper';
import { THEME_OPTIONS } from './theme-options.constants';
import { ThemeMode } from './theme-mode.type';

const THEME_ATTRIBUTE = 'data-theme';
const DARK_QUERY = '(prefers-color-scheme: dark)';
const THEME_KEY = 'theme';
const STORAGE_EVENT = 'storage';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly document = inject(DOCUMENT);

  private readonly follows = inject(KC_FOLLOWS_PAGE);

  readonly theme = signal<ThemeMode>(this.resolve(this.follows ? this.document.documentElement.getAttribute(THEME_ATTRIBUTE) : this.storage.read(THEME_KEY)));

  private readonly front = inject(KcFrontService).front;
  private started = false;

  constructor() {
    if (this.follows) {
      inject(DestroyRef).onDestroy(kcWatchPageAttribute(this.document, THEME_ATTRIBUTE, (value) => this.theme.set(this.resolve(value))));
      return;
    }
    effect(() => {
      if (this.front()) untracked(() => this.started && this.apply(this.theme()));
    });
    const view = this.document.defaultView;
    const onStorage = (event: StorageEvent): void => {
      if (this.storage.concerns(event, THEME_KEY)) this.apply(this.resolve(event.newValue));
    };
    view?.addEventListener(STORAGE_EVENT, onStorage);
    inject(DestroyRef).onDestroy(() => view?.removeEventListener(STORAGE_EVENT, onStorage));
  }

  start(): void {
    if (this.follows) return;
    this.apply(this.theme());
  }

  setTheme(mode: ThemeMode): void {
    if (this.follows) return;
    this.storage.write(THEME_KEY, mode);
    this.apply(mode);
  }

  private resolve(stored: string | null): ThemeMode {
    const known = THEME_OPTIONS.find((option) => option.value === stored);
    if (known) return known.value;
    return this.document.defaultView?.matchMedia?.(DARK_QUERY).matches ? 'dark' : 'light';
  }

  private apply(theme: ThemeMode): void {
    this.started = true;
    if (this.front()) this.document.documentElement.setAttribute(THEME_ATTRIBUTE, theme);
    this.theme.set(theme);
  }
}
