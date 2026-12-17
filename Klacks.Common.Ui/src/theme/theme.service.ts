// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Applies the colour theme: the browser's copy of the owner's choice, else the system preference (dark or light); an unknown
 * stored value counts as no choice and nothing is written at start. The choice itself is stored on the server
 * (PreferenceSyncService), which refreshes the copy after the sign-in; the copy lets the sign-in page show the theme. Sets
 * data-theme on the html element, which color-themes.scss reads. The eight themes and their order are THEME_OPTIONS.
 * @param theme - The theme in use
 * @param mode - The theme to switch to with setTheme; it is stored as the owner's choice
 */
import { DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { PreferenceStorageService } from '../core';
import { THEME_OPTIONS } from './theme-options.constants';
import { ThemeMode } from './theme-mode.type';

const THEME_ATTRIBUTE = 'data-theme';
const DARK_QUERY = '(prefers-color-scheme: dark)';
const THEME_KEY = 'theme';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly document = inject(DOCUMENT);

  readonly theme = signal<ThemeMode>(this.resolveInitial());

  start(): void {
    this.apply(this.theme());
  }

  setTheme(mode: ThemeMode): void {
    this.storage.write(THEME_KEY, mode);
    this.apply(mode);
  }

  private resolveInitial(): ThemeMode {
    const stored = this.storage.read(THEME_KEY);
    const known = THEME_OPTIONS.find((option) => option.value === stored);
    if (known) return known.value;
    return this.document.defaultView?.matchMedia?.(DARK_QUERY).matches ? 'dark' : 'light';
  }

  private apply(theme: ThemeMode): void {
    this.document.documentElement.setAttribute(THEME_ATTRIBUTE, theme);
    this.theme.set(theme);
  }
}
