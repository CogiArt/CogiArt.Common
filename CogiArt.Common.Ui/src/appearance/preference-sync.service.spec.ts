// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_NOTIFIER, KcNotifier, CogiArtCommonConfig, PreferenceStorageService, UiLanguage } from '../core';
import { APP_HANDLED_BODY, APP_HANDLED_STATUS, handledByTestApp } from '../testing/handled-by-app.testing';
import { LanguageService } from '../language';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation } from '../testing/kc-translation.testing';
import { ThemeService } from '../theme';
import { SessionStateService } from '../auth/shared/session-state.service';
import { PreferenceSyncService } from './preference-sync.service';

const PREFERENCES_URL = '/api/preferences';
const THEME_URL = '/api/preferences/theme';
const LANGUAGE_URL = '/api/preferences/language';
const LOAD_ERROR_KEY = 'profile.settings.preferences-load-error';
const SAVE_ERROR_KEY = 'profile.settings.preferences-save-error';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const SERVER_ERROR = { status: 500, statusText: 'Server Error' };

describe('PreferenceSyncService', () => {
  let http: HttpTestingController;
  let storage: { read: ReturnType<typeof vi.fn>; write: ReturnType<typeof vi.fn> };
  let service: PreferenceSyncService;
  let theme: ThemeService;
  let language: LanguageService;
  let failures: string[];
  let notifier: KcNotifier;

  const setup = (
    cachedTheme: string | null,
    cachedLanguage: string | null,
    supportedLanguages?: readonly UiLanguage[],
    config: Partial<CogiArtCommonConfig> = {},
  ): void => {
    storage = {
      read: vi.fn((key: string) => (key === 'theme' ? cachedTheme : key === 'language' ? cachedLanguage : null)),
      write: vi.fn(),
    };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig({ ...(supportedLanguages ? { supportedLanguages } : {}), ...config }),
        { provide: PreferenceStorageService, useValue: storage },
        kcTestTranslation(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(PreferenceSyncService);
    theme = TestBed.inject(ThemeService);
    language = TestBed.inject(LanguageService);
    notifier = TestBed.inject(KC_NOTIFIER);
    failures = [];
    service.failures.subscribe((key) => failures.push(key));
  };

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.removeAttribute('lang');
    TestBed.resetTestingModule();
  });

  it('shows the copy of the browser before the sign-in and asks the server for nothing until load', () => {
    setup('dimmed', 'fr');

    expect(theme.theme()).toBe('dimmed');
    expect(language.language()).toBe('fr');
    http.expectNone(PREFERENCES_URL);
  });

  it('takes the stored values over after the sign-in and refreshes the copy, without writing back', () => {
    setup('light', 'en');

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'oled', language: 'de' });

    expect(theme.theme()).toBe('oled');
    expect(language.language()).toBe('de');
    expect(document.documentElement.getAttribute('data-theme')).toBe('oled');
    expect(storage.write).toHaveBeenCalledWith('theme', 'oled');
    expect(storage.write).toHaveBeenCalledWith('language', 'de');
    http.expectNone(THEME_URL);
    http.expectNone(LANGUAGE_URL);
    expect(failures).toEqual([]);
  });

  it('sends the values of the browser at the first sign-in, so nothing visible changes', () => {
    setup('warm', 'it');

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: null, language: null });
    const themePut = http.expectOne({ method: 'PUT', url: THEME_URL });
    const languagePut = http.expectOne({ method: 'PUT', url: LANGUAGE_URL });

    expect(themePut.request.body).toEqual({ theme: 'warm' });
    expect(languagePut.request.body).toEqual({ language: 'it' });
    themePut.flush(null, NO_CONTENT);
    languagePut.flush(null, NO_CONTENT);
    expect(theme.theme()).toBe('warm');
    expect(language.language()).toBe('it');
    expect(failures).toEqual([]);
  });

  it('sends only the value the server does not hold', () => {
    setup('blue', 'fr');

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: null, language: 'de' });

    const put = http.expectOne({ method: 'PUT', url: THEME_URL });
    expect(put.request.body).toEqual({ theme: 'blue' });
    put.flush(null, NO_CONTENT);
    http.expectNone(LANGUAGE_URL);
    expect(language.language()).toBe('de');
  });

  it('neither shows nor overwrites a value it does not know, which a newer version may have stored', () => {
    setup('blue', 'fr');

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'sepia', language: 'es' });

    expect(theme.theme()).toBe('blue');
    expect(language.language()).toBe('fr');
    http.expectNone(THEME_URL);
    http.expectNone(LANGUAGE_URL);
    expect(failures).toEqual([]);
  });

  it('keeps a choice made after the load left, also when its write has finished before the load answers', () => {
    setup('light', 'en');
    service.load();
    const get = http.expectOne({ method: 'GET', url: PREFERENCES_URL });
    service.changeTheme('dark');
    service.changeLanguage('fr');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, NO_CONTENT);
    http.expectOne({ method: 'PUT', url: LANGUAGE_URL }).flush(null, NO_CONTENT);

    get.flush({ theme: 'light', language: 'en' });

    expect(theme.theme()).toBe('dark');
    expect(language.language()).toBe('fr');
    http.expectNone(THEME_URL);
    http.expectNone(LANGUAGE_URL);
  });

  it('keeps a choice whose write was under way when the load left, also when the write finishes before the load answers', () => {
    setup('light', 'en');
    service.changeTheme('dark');
    const put = http.expectOne({ method: 'PUT', url: THEME_URL });
    service.load();
    const get = http.expectOne({ method: 'GET', url: PREFERENCES_URL });
    put.flush(null, NO_CONTENT);

    get.flush({ theme: 'light', language: 'en' });

    expect(theme.theme()).toBe('dark');
    http.expectNone(THEME_URL);
  });

  it('reports no error of an earlier load that a later load replaced', () => {
    setup('light', 'en');
    service.load();
    service.load();
    const [earlier, latest] = http.match({ method: 'GET', url: PREFERENCES_URL });

    latest.flush({ theme: 'warm', language: 'fr' });
    earlier.flush(null, SERVER_ERROR);

    expect(failures).toEqual([]);
    expect(theme.theme()).toBe('warm');
  });

  it('sends a failed choice again also over a value it does not know, because the owner chose it', () => {
    setup('light', 'en');
    service.changeTheme('oled');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, SERVER_ERROR);

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'sepia', language: 'en' });

    const retry = http.expectOne({ method: 'PUT', url: THEME_URL });
    expect(retry.request.body).toEqual({ theme: 'oled' });
    retry.flush(null, NO_CONTENT);
  });

  it('takes over only the answer of the latest load, also when an earlier load answers after it', () => {
    setup('light', 'en');
    service.load();
    service.load();
    const [earlier, latest] = http.match({ method: 'GET', url: PREFERENCES_URL });

    latest.flush({ theme: 'warm', language: 'fr' });
    earlier.flush({ theme: 'dark', language: 'de' });

    expect(theme.theme()).toBe('warm');
    expect(language.language()).toBe('fr');
  });

  it('takes the server value over again with the next load after a choice that was stored', () => {
    setup('light', 'en');
    service.changeTheme('dark');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, NO_CONTENT);

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'warm', language: 'en' });

    expect(theme.theme()).toBe('warm');
    http.expectNone(THEME_URL);
  });

  it('applies a theme at once and stores it on the server', () => {
    setup('light', 'en');

    service.changeTheme('high-contrast');

    expect(theme.theme()).toBe('high-contrast');
    expect(storage.write).toHaveBeenCalledWith('theme', 'high-contrast');
    const put = http.expectOne({ method: 'PUT', url: THEME_URL });
    expect(put.request.body).toEqual({ theme: 'high-contrast' });
    put.flush(null, NO_CONTENT);
    expect(failures).toEqual([]);
  });

  it('applies a language at once and stores it on the server', () => {
    setup('light', 'en');

    service.changeLanguage('fr');

    expect(language.language()).toBe('fr');
    expect(document.documentElement.lang).toBe('fr');
    const put = http.expectOne({ method: 'PUT', url: LANGUAGE_URL });
    expect(put.request.body).toEqual({ language: 'fr' });
    put.flush(null, NO_CONTENT);
    expect(failures).toEqual([]);
  });

  it('keeps a choice whose write is still under way when a load answers meanwhile', () => {
    setup('light', 'en');
    service.changeTheme('dark');
    service.load();

    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'light', language: 'en' });

    expect(theme.theme()).toBe('dark');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, NO_CONTENT);
  });

  it('keeps a choice whose write failed and reports the error key; the next load sends it again', () => {
    setup('light', 'en');
    service.changeTheme('oled');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, SERVER_ERROR);

    expect(failures).toEqual([SAVE_ERROR_KEY]);
    expect(notifier.error).toHaveBeenCalledWith(SAVE_ERROR_KEY);
    expect(theme.theme()).toBe('oled');

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'light', language: 'en' });

    expect(theme.theme()).toBe('oled');
    const retry = http.expectOne({ method: 'PUT', url: THEME_URL });
    expect(retry.request.body).toEqual({ theme: 'oled' });
    retry.flush(null, NO_CONTENT);
  });

  it('goes back to the stored value and names the reason when the server refuses a write', () => {
    setup('light', 'en');
    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'light', language: 'en' });

    service.changeTheme('oled');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, {
      status: 403,
      statusText: 'Forbidden',
      headers: { 'X-Kc-Restricted': 'recovery' },
    });

    expect(theme.theme()).toBe('light');
    expect(failures).toEqual(['errors.recovery-restricted']);
    expect(notifier.error).toHaveBeenCalledWith('errors.recovery-restricted');

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'light', language: 'en' });
    http.expectNone(THEME_URL);
  });

  it('goes back to the last value the server took, and leaves a later choice alone', () => {
    setup('light', 'en');
    service.changeTheme('dark');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, NO_CONTENT);

    service.changeTheme('oled');
    service.changeTheme('warm');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, { status: 403, statusText: 'Forbidden' });
    expect(theme.theme()).toBe('warm');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, { status: 403, statusText: 'Forbidden' });

    expect(theme.theme()).toBe('dark');
  });

  it('never sends a refused value again, also when the server holds none', () => {
    setup('warm', 'en');
    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: null, language: 'en' });
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, { status: 403, statusText: 'Forbidden' });

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: null, language: 'en' });

    http.expectNone(THEME_URL);
    expect(theme.theme()).toBe('warm');
  });

  it('goes back after a refused choice although the server was never read', () => {
    setup('light', 'en');

    service.changeTheme('oled');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, { status: 403, statusText: 'Forbidden' });

    expect(theme.theme()).toBe('light');
  });

  it('forgets the refused values at a sign-out', () => {
    setup('warm', 'en');
    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: null, language: 'en' });
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, { status: 403, statusText: 'Forbidden' });

    TestBed.inject(SessionStateService).load().subscribe();
    http.expectOne('/api/session').flush({ state: 'SignedOut' });
    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: null, language: 'en' });

    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, NO_CONTENT);
  });

  it('takes the server value over again once a failed write was sent successfully', () => {
    setup('light', 'en');
    service.changeLanguage('it');
    http.expectOne({ method: 'PUT', url: LANGUAGE_URL }).error(new ProgressEvent('error'));
    service.changeLanguage('it');
    http.expectOne({ method: 'PUT', url: LANGUAGE_URL }).flush(null, NO_CONTENT);

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'light', language: 'de' });

    expect(language.language()).toBe('de');
    http.expectNone(LANGUAGE_URL);
  });

  it('reports the error key to the notifier and keeps the copy when the server cannot be read', () => {
    setup('warm', 'it');

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush(null, SERVER_ERROR);

    expect(failures).toEqual([LOAD_ERROR_KEY]);
    expect(notifier.error).toHaveBeenCalledExactlyOnceWith(LOAD_ERROR_KEY);
    expect(theme.theme()).toBe('warm');
    expect(language.language()).toBe('it');
  });

  it('reports the error key when a first-sign-in write fails', () => {
    setup('warm', 'it');

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'warm', language: null });
    http.expectOne({ method: 'PUT', url: LANGUAGE_URL }).flush(null, SERVER_ERROR);

    expect(failures).toEqual([SAVE_ERROR_KEY]);
  });

  it('reports nothing when the session has ended (401), because the sign-in page takes over', () => {
    setup('light', 'en');

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });
    service.changeTheme('dark');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(failures).toEqual([]);
    expect(notifier.error).not.toHaveBeenCalled();
  });

  it('reports nothing for a failure the app handles itself, and the error of any other', () => {
    setup('light', 'en', undefined, { errorHandledByApp: handledByTestApp });

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush(APP_HANDLED_BODY, APP_HANDLED_STATUS);
    service.changeTheme('dark');
    http.expectOne({ method: 'PUT', url: THEME_URL }).flush(APP_HANDLED_BODY, APP_HANDLED_STATUS);

    expect(failures).toEqual([]);
    expect(notifier.error).not.toHaveBeenCalled();

    service.changeLanguage('de');
    http.expectOne({ method: 'PUT', url: LANGUAGE_URL }).flush(null, SERVER_ERROR);

    expect(failures).toEqual([SAVE_ERROR_KEY]);
  });

  it('runs quick changes of one value one after the other, so the last choice is the one that stays', () => {
    setup('light', 'en');

    service.changeTheme('dark');
    service.changeTheme('warm');
    const first = http.expectOne({ method: 'PUT', url: THEME_URL });
    expect(first.request.body).toEqual({ theme: 'dark' });
    first.flush(null, NO_CONTENT);

    const second = http.expectOne({ method: 'PUT', url: THEME_URL });
    expect(second.request.body).toEqual({ theme: 'warm' });
    second.flush(null, NO_CONTENT);
    expect(theme.theme()).toBe('warm');
  });

  it('does not take a server value over while a queued write of that value still waits', () => {
    setup('light', 'en');
    service.changeLanguage('fr');
    service.changeLanguage('it');
    http.expectOne({ method: 'PUT', url: LANGUAGE_URL }).flush(null, NO_CONTENT);

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'light', language: 'fr' });

    expect(language.language()).toBe('it');
    expect(http.expectOne({ method: 'PUT', url: LANGUAGE_URL }).request.body).toEqual({ language: 'it' });
  });
  it('neither shows nor overwrites a stored language the app does not offer', () => {
    setup('blue', 'de', ['de', 'en']);

    service.load();
    http.expectOne({ method: 'GET', url: PREFERENCES_URL }).flush({ theme: 'blue', language: 'fr' });

    expect(language.language()).toBe('de');
    http.expectNone(LANGUAGE_URL);
    expect(failures).toEqual([]);
  });

  it('does not upload a value again that another window stored', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({ storagePrefix: 'app.' }), kcTestTranslation()],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(PreferenceSyncService);

    for (const [key, newValue] of [
      ['app.theme', 'oled'],
      ['app.language', 'fr'],
    ]) {
      window.dispatchEvent(new StorageEvent('storage', { key, newValue, storageArea: window.localStorage }));
    }

    expect(TestBed.inject(ThemeService).theme()).toBe('oled');
    expect(TestBed.inject(LanguageService).language()).toBe('fr');
    http.expectNone(THEME_URL);
    http.expectNone(LANGUAGE_URL);
  });

  it('asks the server below the API base of the app', () => {
    storage = { read: vi.fn().mockReturnValue(null), write: vi.fn() };
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({ apiBase: '/backend' }), kcTestTranslation()],
    });
    http = TestBed.inject(HttpTestingController);

    TestBed.inject(PreferenceSyncService).load();

    http.expectOne({ method: 'GET', url: '/backend/preferences' }).flush({ theme: 'dark', language: 'de' });
  });
});
