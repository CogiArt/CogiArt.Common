// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Chooses and applies the UI language among the languages the app supports (KC_SUPPORTED_LANGUAGES): the browser's copy of the
 * owner's choice, else the browser language, else the app's fallback language (KC_FALLBACK_LANGUAGE: English if offered, else
 * the first supported language, unless the app names another); a stored or browser language the
 * app does not support is ignored and nothing is written at start. The choice is kept as a copy in the browser and mirrored into
 * the lang attribute of the page; the translation loader fetches its language file. The choice itself is stored on the server
 * (PreferenceSyncService), which refreshes the copy after the sign-in; the copy lets the sign-in page show the language. A choice
 * made in another window of the app (the storage event of the copy) is applied the same way, a removed or unsupported value like at
 * start; it is neither written back nor sent to the server.
 * @param language - The language in use
 * @param start - Applies the initial language and returns the load of its language file, which the app start waits for
 */
import { DestroyRef, DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { KC_FALLBACK_LANGUAGE, KC_SUPPORTED_LANGUAGES, PreferenceStorageService, UiLanguage } from '../core';
import { KC_FOLLOWS_PAGE } from '../core/page-appearance/kc-follows-page.token';
import { kcWatchPageAttribute } from '../core/page-appearance/kc-watch-page-attribute.helper';
import { primaryLanguageSubtag } from './primary-language-subtag.helper';

const LANGUAGE_KEY = 'language';
const LANGUAGE_ATTRIBUTE = 'lang';
const STORAGE_EVENT = 'storage';

@Injectable({ providedIn: 'root' })
export class LanguageService {
  private readonly translate = inject(TranslateService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly document = inject(DOCUMENT);
  private readonly languages = inject(KC_SUPPORTED_LANGUAGES);
  private readonly fallback = inject(KC_FALLBACK_LANGUAGE);

  private readonly follows = inject(KC_FOLLOWS_PAGE);

  readonly language = signal<UiLanguage>(this.resolve(this.follows ? this.document.documentElement.getAttribute(LANGUAGE_ATTRIBUTE) : this.storage.read(LANGUAGE_KEY)));

  constructor() {
    if (this.follows) {
      inject(DestroyRef).onDestroy(
        kcWatchPageAttribute(this.document, LANGUAGE_ATTRIBUTE, (value) => {
          const language = this.resolve(value);
          if (language !== this.language()) this.apply(language);
        }),
      );
      return;
    }
    const view = this.document.defaultView;
    const onStorage = (event: StorageEvent): void => {
      if (this.storage.concerns(event, LANGUAGE_KEY)) this.apply(this.resolve(event.newValue));
    };
    view?.addEventListener(STORAGE_EVENT, onStorage);
    inject(DestroyRef).onDestroy(() => view?.removeEventListener(STORAGE_EVENT, onStorage));
  }

  start(): Observable<unknown> {
    return this.apply(this.language());
  }

  setLanguage(language: UiLanguage): void {
    if (this.follows) return;
    this.storage.write(LANGUAGE_KEY, language);
    this.apply(language);
  }

  supported(code: string | null): UiLanguage | undefined {
    return this.languages.find((language) => language === code);
  }

  private resolve(stored: string | null): UiLanguage {
    const browser = primaryLanguageSubtag(this.document.defaultView?.navigator.language ?? '');
    return this.supported(stored) ?? this.supported(browser) ?? this.fallback;
  }

  private apply(language: UiLanguage): Observable<unknown> {
    const load = this.translate.use(language);
    if (!this.follows) this.document.documentElement.lang = language;
    this.language.set(language);
    return load;
  }
}
