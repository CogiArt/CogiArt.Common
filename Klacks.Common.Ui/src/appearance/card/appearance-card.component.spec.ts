// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcLanguageHooks, PreferenceStorageService, UiLanguage } from '../../core';
import { LanguageService } from '../../language';
import { textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { ThemeService } from '../../theme';
import { AppearanceCardComponent } from './appearance-card.component';

const THEME_SELECT = 'kc-appearance-theme-select';
const LANGUAGE_SELECT = 'kc-appearance-language-select';
const LANGUAGE_URL = '/api/preferences/language';
const THEME_URL = '/api/preferences/theme';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('AppearanceCardComponent', () => {
  const create = (options: { supportedLanguages?: readonly UiLanguage[]; languageHooks?: KcLanguageHooks } = {}) => {
    const storage = { read: vi.fn().mockReturnValue(null), write: vi.fn() };
    TestBed.configureTestingModule({
      imports: [AppearanceCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig(options),
        kcTestTranslation(),
        { provide: PreferenceStorageService, useValue: storage },
      ],
    });
    useEnglish();
    const fixture = TestBed.createComponent(AppearanceCardComponent);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement, storage, http: TestBed.inject(HttpTestingController) };
  };

  const optionsOf = (host: HTMLElement, selectId: string): HTMLOptionElement[] =>
    Array.from(host.querySelectorAll<HTMLOptionElement>(`#${selectId} option`));

  const choose = (fixture: ComponentFixture<AppearanceCardComponent>, selectId: string, value: string): void => {
    const select = (fixture.nativeElement as HTMLElement).querySelector(`#${selectId}`) as HTMLSelectElement;
    select.value = value;
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  };

  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.removeAttribute('lang');
    TestBed.resetTestingModule();
  });

  it('shows the card header and labels both selects', () => {
    const { host } = create();

    expect(textOf(host.querySelector('#kc-appearance-header'))).toBe('Personal settings');
    expect(textOf(host.querySelector(`label[for="${THEME_SELECT}"]`))).toBe('Theme');
    expect(textOf(host.querySelector(`label[for="${LANGUAGE_SELECT}"]`))).toBe('Selected language:');
  });

  it('offers the eight themes in the order of the sister product, with translated names, and selects the current one', () => {
    const { host } = create();
    const themes = optionsOf(host, THEME_SELECT);

    expect(themes.map((option) => option.value)).toEqual(['light', 'klacks', 'dark', 'high-contrast', 'blue', 'warm', 'oled', 'dimmed']);
    expect(themes.map((option) => textOf(option))).toEqual(['Light', 'Klacks', 'Dark', 'High Contrast', 'Blue', 'Warm', 'OLED Dark', 'Dimmed']);
    expect(themes.filter((option) => option.selected).map((option) => option.value)).toEqual([TestBed.inject(ThemeService).theme()]);
  });

  it('applies the chosen theme at once, keeps the copy in the browser and stores it on the server', () => {
    const { fixture, storage, http } = create();

    choose(fixture, THEME_SELECT, 'klacks');
    const put = http.expectOne({ method: 'PUT', url: THEME_URL });
    expect(put.request.body).toEqual({ theme: 'klacks' });
    put.flush(null, NO_CONTENT);

    expect(TestBed.inject(ThemeService).theme()).toBe('klacks');
    expect(document.documentElement.getAttribute('data-theme')).toBe('klacks');
    expect(storage.write).toHaveBeenCalledWith('theme', 'klacks');
  });

  it('ignores a value that is not one of the themes', () => {
    const { fixture, storage, http } = create();
    const before = TestBed.inject(ThemeService).theme();

    choose(fixture, THEME_SELECT, 'sepia');

    expect(TestBed.inject(ThemeService).theme()).toBe(before);
    expect(storage.write).not.toHaveBeenCalled();
    http.expectNone(THEME_URL);
  });

  it('keeps a theme write running when the page is left at once', () => {
    const { fixture, http } = create();

    choose(fixture, THEME_SELECT, 'dimmed');
    fixture.destroy();

    const put = http.expectOne({ method: 'PUT', url: THEME_URL });
    expect(put.cancelled).toBe(false);
    put.flush(null, NO_CONTENT);
  });

  it('says that theme and language are stored on the server for every device, and shows the app hint under the language', () => {
    const { host } = create();

    expect(textOf(host.querySelector('#kc-appearance-server-hint'))).toBe(
      'Theme and language are stored on the server and apply on every device you sign in on.',
    );
    expect(textOf(host.querySelector('#kc-appearance-language-hint'))).toBe('The app hint about the language.');
    expect(host.querySelector(`#${LANGUAGE_SELECT}`)?.getAttribute('aria-describedby')).toBe('kc-appearance-language-hint');
  });

  it('names every language in its own language and selects the current one', () => {
    const { host } = create();
    const languages = optionsOf(host, LANGUAGE_SELECT);

    expect(languages.map((option) => option.value)).toEqual(['de', 'en', 'fr', 'it']);
    expect(languages.map((option) => textOf(option))).toEqual(['Deutsch', 'English', 'Français', 'Italiano']);
    expect(languages.filter((option) => option.selected).map((option) => option.value)).toEqual([TestBed.inject(LanguageService).language()]);
  });

  it('offers only the languages the app supports and sends nothing for another one', () => {
    const { fixture, host, http } = create({ supportedLanguages: ['de', 'en'] });

    expect(optionsOf(host, LANGUAGE_SELECT).map((option) => option.value)).toEqual(['de', 'en']);

    choose(fixture, LANGUAGE_SELECT, 'fr');

    http.expectNone(LANGUAGE_URL);
  });

  it('switches and stores the chosen language, and the card follows it', () => {
    const { fixture, host, storage, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'de');
    http.expectOne({ method: 'PUT', url: LANGUAGE_URL }).flush(null, NO_CONTENT);

    expect(TestBed.inject(LanguageService).language()).toBe('de');
    expect(document.documentElement.lang).toBe('de');
    expect(storage.write).toHaveBeenCalledWith('language', 'de');
    expect(textOf(host.querySelector('#kc-appearance-header'))).toBe('Persönliche Einstellungen');
  });

  it('stores quick language changes one after the other, so the last choice is the one that stays', () => {
    const { fixture, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'fr');
    choose(fixture, LANGUAGE_SELECT, 'it');
    const first = http.expectOne({ method: 'PUT', url: LANGUAGE_URL });
    expect(first.request.body).toEqual({ language: 'fr' });
    first.flush(null, NO_CONTENT);

    const second = http.expectOne({ method: 'PUT', url: LANGUAGE_URL });
    expect(second.request.body).toEqual({ language: 'it' });
    second.flush(null, NO_CONTENT);
  });

  it('tells the language hooks of the app about each chosen language', () => {
    const hooks = { changed: vi.fn() };
    const { fixture, http } = create({ languageHooks: hooks });

    choose(fixture, LANGUAGE_SELECT, 'fr');
    choose(fixture, LANGUAGE_SELECT, 'es');
    http.expectOne({ method: 'PUT', url: LANGUAGE_URL }).flush(null, NO_CONTENT);

    expect(hooks.changed.mock.calls).toEqual([['fr']]);
  });

  it('works without language hooks', () => {
    const { fixture, http } = create();

    expect(() => choose(fixture, LANGUAGE_SELECT, 'it')).not.toThrow();
    http.expectOne({ method: 'PUT', url: LANGUAGE_URL }).flush(null, NO_CONTENT);
  });
});
