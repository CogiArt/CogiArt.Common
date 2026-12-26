// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PreferenceSyncService } from '../../appearance/preference-sync.service';
import { LanguageService } from '../../language';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { ThemeService } from '../../theme';
import { KC_NOTIFIER } from '../kc-tokens';
import { PreferenceStorageService } from '../preference-storage.service';
import { KC_FOLLOWS_PAGE } from './kc-follows-page.token';

describe('an app inside a page shared by several apps', () => {
  const root = document.documentElement;
  const storage = { read: (key: string) => (key === 'theme' ? 'dark' : 'it'), write: vi.fn(), concerns: () => true };

  beforeEach(() => {
    root.setAttribute('data-theme', 'light');
    root.lang = 'de';
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig({}),
        kcTestTranslation(),
        { provide: KC_NOTIFIER, useValue: { error: vi.fn(), success: vi.fn() } },
        { provide: PreferenceStorageService, useValue: storage },
        { provide: KC_FOLLOWS_PAGE, useValue: true },
      ],
    });
  });
  afterEach(() => {
    root.removeAttribute('data-theme');
    root.lang = '';
  });

  it('shows the theme and language of the page, never its own', () => {
    const theme = TestBed.inject(ThemeService);
    const language = TestBed.inject(LanguageService);
    theme.start();
    language.start();
    theme.setTheme('dark');
    language.setLanguage('it');

    expect([theme.theme(), language.language()]).toEqual(['light', 'de']);
    expect([root.getAttribute('data-theme'), root.lang]).toEqual(['light', 'de']);
    expect(storage.write).not.toHaveBeenCalled();
  });

  it('passes the values of the page on to its own server, at the sign-in and at every change, and only what differs', async () => {
    const http = TestBed.inject(HttpTestingController);
    TestBed.inject(PreferenceSyncService).load();
    TestBed.tick();
    http.expectOne('/api/preferences').flush({ theme: 'dark', language: 'de' });
    TestBed.tick();
    const theme = http.expectOne('/api/preferences/theme');
    expect(theme.request.body).toEqual({ theme: 'light' });
    theme.flush(null, { status: 500, statusText: 'Server Error' });

    root.lang = 'fr';
    await Promise.resolve();
    TestBed.tick();
    expect(http.expectOne('/api/preferences/language').request.body).toEqual({ language: 'fr' });
    http.verify();
    expect(TestBed.inject(KC_NOTIFIER).error).not.toHaveBeenCalled();
  });

  it('follows a change of the page', async () => {
    const theme = TestBed.inject(ThemeService);
    const language = TestBed.inject(LanguageService);
    root.setAttribute('data-theme', 'blue');
    root.lang = 'fr';
    await Promise.resolve();

    expect([theme.theme(), language.language()]).toEqual(['blue', 'fr']);
  });
});
