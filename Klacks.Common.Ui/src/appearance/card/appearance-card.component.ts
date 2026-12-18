// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card with the personal display settings, built like the sister product's custom-setting card: the colour theme (eight themes)
 * and the UI language, each language named in its own language and only the languages the app supports. A choice applies at once
 * and is stored on the server, so it follows the owner on every device (the browser keeps a copy for the sign-in page); a value
 * outside the lists is ignored. PreferenceSyncService runs the writes of each value one after the other, so the last choice is
 * the one that stays, also when the owner leaves the page at once. After a language choice the app's optional KC_LANGUAGE_HOOKS
 * is told, e.g. to let other texts of the app follow the language. The hint under the language is the app's own text
 * (profile.settings.language-hint).
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KC_LANGUAGE_HOOKS, KC_SUPPORTED_LANGUAGES, LANGUAGE_DISPLAY_NAMES } from '../../core';
import { LanguageService } from '../../language';
import { THEME_OPTIONS, ThemeService } from '../../theme';
import { PreferenceSyncService } from '../preference-sync.service';

@Component({
  selector: 'kc-appearance-card',
  imports: [TranslateModule],
  templateUrl: './appearance-card.component.html',
  styleUrl: './appearance-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppearanceCardComponent {
  private readonly themeService = inject(ThemeService);
  private readonly languageService = inject(LanguageService);
  private readonly preferences = inject(PreferenceSyncService);
  private readonly languageHooks = inject(KC_LANGUAGE_HOOKS, { optional: true });

  readonly themes = THEME_OPTIONS;
  readonly languages = inject(KC_SUPPORTED_LANGUAGES);
  readonly displayNames = LANGUAGE_DISPLAY_NAMES;
  readonly selectedTheme = this.themeService.theme;
  readonly selectedLanguage = this.languageService.language;

  onThemeChanged(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const option = this.themes.find((theme) => theme.value === value);
    if (option) this.preferences.changeTheme(option.value);
  }

  onLanguageChanged(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const language = this.languageService.supported(value);
    if (!language) return;
    this.preferences.changeLanguage(language);
    this.languageHooks?.changed(language);
  }
}
