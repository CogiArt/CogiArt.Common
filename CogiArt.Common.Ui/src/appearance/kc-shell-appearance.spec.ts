// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KcShellBridgeService } from '../core';
import { PreferenceStorageService } from '../core';
import { LanguageService } from '../language';
import { fakeShell, FakeShell } from '../testing/fake-shell.testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation } from '../testing/kc-translation.testing';
import { ThemeService } from '../theme';
import { KcShellAppearanceService } from './kc-shell-appearance.service';
import { PreferenceSyncService } from './preference-sync.service';

const PREFERENCES_URL = '/api/preferences';
const APPEARANCE = '/__shell/appearance?';

describe('appearance shared through the client shell', () => {
  let shell: FakeShell;
  let http: HttpTestingController;
  let preferences: PreferenceSyncService;
  let theme: ThemeService;
  let language: LanguageService;
  let copy: Record<string, string>;

  const reported = (): string[] => shell.navigations.filter((address) => address.startsWith(APPEARANCE));
  const settle = (milliseconds = 2000): Promise<unknown> => vi.advanceTimersByTimeAsync(milliseconds);
  const post = (themeValue: unknown, languageValue: unknown): void => shell.post({ kc: 2, type: 'appearance', theme: themeValue, language: languageValue });
  const load = (storedTheme: string | null, storedLanguage: string | null): void => {
    preferences.load();
    http.expectOne(PREFERENCES_URL).flush({ theme: storedTheme, language: storedLanguage });
  };
  const writes = (): string[] => http.match((request) => request.method === 'PUT').map((call) => call.request.url);

  const start = async ({ appearance = true, listening = true, panel = false } = {}): Promise<void> => {
    shell = fakeShell(2, true, undefined, appearance);
    shell.view['navigator'] = { language: 'en' };
    shell.view['addEventListener'] = () => undefined;
    shell.view['removeEventListener'] = () => undefined;
    const fakeDocument = new Proxy(document, {
      get: (target, property) => {
        if (property === 'defaultView') return shell.view;
        const value = Reflect.get(target, property, target);
        return typeof value === 'function' ? value.bind(target) : value;
      },
    });
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig(),
        kcTestTranslation(),
        { provide: DOCUMENT, useValue: fakeDocument },
        {
          provide: PreferenceStorageService,
          useValue: { read: (key: string) => copy[key] ?? null, write: (key: string, value: string) => (copy[key] = value), concerns: () => false },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    preferences = TestBed.inject(PreferenceSyncService);
    theme = TestBed.inject(ThemeService);
    language = TestBed.inject(LanguageService);
    const shared = TestBed.inject(KcShellAppearanceService);
    if (panel) shared.listenOnly();
    else if (listening) TestBed.inject(KcShellBridgeService).start();
    await settle(300);
  };

  beforeEach(() => {
    vi.useFakeTimers();
    copy = { theme: 'light', language: 'en' };
  });
  afterEach(() => {
    vi.useRealTimers();
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.removeAttribute('lang');
    TestBed.resetTestingModule();
  });

  it('shows what the shell posts, keeps a copy for the next start and writes nothing', async () => {
    await start();

    post('warm', 'de');

    expect(theme.theme()).toBe('warm');
    expect(language.language()).toBe('de');
    expect(copy).toEqual({ theme: 'warm', language: 'de' });
    expect(writes()).toEqual([]);
    expect(reported()).toEqual([]);
  });

  it('ignores a theme or language it does not know', async () => {
    await start();

    post('neon', 'xx');

    expect(theme.theme()).toBe('light');
    expect(language.language()).toBe('en');
  });

  it('keeps the value of the shell over a server value read later, and writes nothing', async () => {
    await start();
    post('warm', 'de');

    load('dark', 'fr');
    await settle();

    expect(theme.theme()).toBe('warm');
    expect(language.language()).toBe('de');
    expect(writes()).toEqual([]);
    expect(reported()).toEqual([]);
  });

  it('never sends the copy the shell filled to a server without a value', async () => {
    await start();
    post('warm', 'de');

    load(null, null);
    await settle();

    expect(writes()).toEqual([]);
  });

  it('tells the shell the stored values once and shows them only when the shell does not answer', async () => {
    await start();

    load('dark', 'fr');
    expect(theme.theme()).toBe('light');
    await settle();
    load('dark', 'fr');
    await settle();

    expect(reported()).toEqual([`${APPEARANCE}theme=dark&language=fr&by=stored`]);
    expect(theme.theme()).toBe('dark');
    expect(language.language()).toBe('fr');
    expect(writes()).toEqual([]);
  });

  it('never shows the stored value when the shell answers with its own', async () => {
    await start();
    load('dark', 'fr');
    await settle(300);

    post('warm', 'de');
    await settle();

    expect(theme.theme()).toBe('warm');
    expect(language.language()).toBe('de');
  });

  it('sends the stored values only after it said that it listens, not in the same task', async () => {
    await start({ listening: false });
    TestBed.inject(KcShellBridgeService).start();

    load('dark', 'fr');
    await settle(250);
    expect(shell.navigations).toEqual(['/__shell/listen?contract=2']);
    await settle();

    expect(reported()).toHaveLength(1);
  });

  it('saves a choice of the person as before and reports it to the shell', async () => {
    await start();
    post('warm', 'de');

    preferences.changeTheme('oled');

    expect(reported()).toEqual([`${APPEARANCE}theme=oled&language=de&by=owner`]);
    expect(writes()).toEqual(['/api/preferences/theme']);
  });

  it('reports a choice also from a window that does not listen', async () => {
    await start({ listening: false });

    preferences.changeLanguage('it');

    expect(reported()).toEqual([`${APPEARANCE}theme=light&language=it&by=owner`]);
    expect(writes()).toEqual(['/api/preferences/language']);
  });

  it('writes the failed choice of the person again, not the value the shell showed since', async () => {
    await start();
    preferences.changeTheme('oled');
    http.expectOne('/api/preferences/theme').flush(null, { status: 500, statusText: 'Server Error' });
    post('warm', 'de');

    load('light', 'en');

    expect(http.expectOne('/api/preferences/theme').request.body).toEqual({ theme: 'oled' });
  });

  it('goes back to what was shown before a refused choice, not to the value the app holds', async () => {
    await start();
    post('oled', 'en');
    load('light', 'en');
    await settle();

    preferences.changeTheme('warm');
    http.expectOne('/api/preferences/theme').flush(null, { status: 403, statusText: 'Forbidden' });

    expect(theme.theme()).toBe('oled');
    expect(reported().at(-1)).toBe(`${APPEARANCE}theme=oled&language=en&by=owner`);
  });

  it('lets a panel listen and show, but never send a value', async () => {
    await start({ panel: true });

    load('dark', 'fr');
    await settle();
    post('warm', 'de');

    expect(shell.navigations).toEqual(['/__shell/listen?contract=2']);
    expect(theme.theme()).toBe('warm');
  });

  it('behaves as before with a shell that does not know the address', async () => {
    await start({ appearance: false });

    load('dark', 'fr');
    preferences.changeTheme('oled');
    post('warm', 'de');
    await settle();

    expect(reported()).toEqual([]);
    expect(theme.theme()).toBe('oled');
    expect(language.language()).toBe('fr');
  });

  it('lets a panel stay silent with a shell that does not know the address', async () => {
    await start({ appearance: false, panel: true });

    expect(shell.navigations).toEqual([]);
  });
});
