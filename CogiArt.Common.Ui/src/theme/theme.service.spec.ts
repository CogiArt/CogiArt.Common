// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { PreferenceStorageService } from '../core';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { THEME_OPTIONS } from './theme-options.constants';
import { ThemeService } from './theme.service';

const SISTER_PRODUCT_ORDER = ['light', 'klacks', 'dark', 'high-contrast', 'blue', 'warm', 'oled', 'dimmed'];
const ORIGINAL_MATCH_MEDIA = Object.getOwnPropertyDescriptor(document.defaultView as Window, 'matchMedia');

/** The window is shared with the specs that run after this one, so a stub must not stay on it. */
function restoreMatchMedia(): void {
  const view = document.defaultView as Window;
  if (ORIGINAL_MATCH_MEDIA) Object.defineProperty(view, 'matchMedia', ORIGINAL_MATCH_MEDIA);
  else delete (view as { matchMedia?: unknown }).matchMedia;
}

describe('ThemeService', () => {
  const setup = (stored: string | null, systemPrefersDark: boolean | null) => {
    const view = document.defaultView as Window & typeof globalThis;
    if (systemPrefersDark === null) {
      Object.defineProperty(view, 'matchMedia', { value: undefined, configurable: true, writable: true });
    } else {
      Object.defineProperty(view, 'matchMedia', {
        value: vi.fn().mockReturnValue({ matches: systemPrefersDark }),
        configurable: true,
        writable: true,
      });
    }
    const storage = { read: vi.fn().mockReturnValue(stored), write: vi.fn() };
    TestBed.configureTestingModule({ providers: [{ provide: PreferenceStorageService, useValue: storage }] });
    return { storage, service: TestBed.inject(ThemeService) };
  };

  afterEach(() => {
    vi.restoreAllMocks();
    restoreMatchMedia();
    document.documentElement.removeAttribute('data-theme');
    TestBed.resetTestingModule();
  });

  it('offers the eight themes of the sister product in its order, each with a translation key', () => {
    expect(THEME_OPTIONS.map((option) => option.value)).toEqual(SISTER_PRODUCT_ORDER);
    expect(THEME_OPTIONS.map((option) => option.labelKey)).toEqual(SISTER_PRODUCT_ORDER.map((value) => `theme.${value}`));
  });

  it.each(SISTER_PRODUCT_ORDER)('applies a stored %s choice as data-theme on the html element', (stored) => {
    const { service } = setup(stored, false);

    service.start();

    expect(service.theme()).toBe(stored);
    expect(document.documentElement.getAttribute('data-theme')).toBe(stored);
  });

  it('follows a dark system preference when nothing is stored, and stores nothing at start', () => {
    const { service, storage } = setup(null, true);

    service.start();

    expect(service.theme()).toBe('dark');
    expect(storage.write).not.toHaveBeenCalled();
  });

  it('uses light when nothing is stored and the browser cannot tell', () => {
    const { service } = setup(null, null);

    expect(service.theme()).toBe('light');
  });

  it('uses the system rule for an unknown stored value', () => {
    const { service } = setup('sepia', true);

    expect(service.theme()).toBe('dark');
  });

  it('switches to the chosen theme and stores the choice under the theme key', () => {
    const { service, storage } = setup('light', false);
    service.start();

    service.setTheme('klacks');

    expect(service.theme()).toBe('klacks');
    expect(document.documentElement.getAttribute('data-theme')).toBe('klacks');
    expect(storage.write).toHaveBeenCalledWith('theme', 'klacks');
  });
});

describe('ThemeService following another window', () => {
  const KEY = 'app.theme';
  const view = document.defaultView as Window & typeof globalThis;

  const announce = (key: string | null, newValue: string | null, storageArea: Storage = view.localStorage): void => {
    view.dispatchEvent(new StorageEvent('storage', { key, newValue, storageArea }));
  };

  const setup = () => {
    Object.defineProperty(view, 'matchMedia', {
      value: vi.fn().mockReturnValue({ matches: true }),
      configurable: true,
      writable: true,
    });
    view.localStorage.setItem(KEY, 'warm');
    TestBed.configureTestingModule({ providers: [kcTestConfig({ storagePrefix: 'app.' })] });
    const write = vi.spyOn(TestBed.inject(PreferenceStorageService), 'write');
    const service = TestBed.inject(ThemeService);
    service.start();
    return { write, service };
  };

  beforeEach(() => view.localStorage.clear());

  afterEach(() => {
    vi.restoreAllMocks();
    restoreMatchMedia();
    view.localStorage.clear();
    view.sessionStorage.clear();
    document.documentElement.removeAttribute('data-theme');
    TestBed.resetTestingModule();
  });

  it('applies the theme chosen in another window and writes nothing back', () => {
    const { service, write } = setup();

    announce(KEY, 'oled');

    expect(service.theme()).toBe('oled');
    expect(document.documentElement.getAttribute('data-theme')).toBe('oled');
    expect(write).not.toHaveBeenCalled();
  });

  it.each([
    ['the key is removed', KEY, null],
    ['the whole storage is cleared', null, null],
    ['the value is unknown', KEY, 'sepia'],
  ])('follows the startup rule when %s', (_case, key, value) => {
    const { service, write } = setup();

    announce(key, value);

    expect(service.theme()).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
    expect(write).not.toHaveBeenCalled();
  });

  it('ignores other keys, other apps and the session storage', () => {
    const { service } = setup();

    announce('app.language', 'oled');
    announce('other.theme', 'oled');
    announce(KEY, 'oled', view.sessionStorage);

    expect(service.theme()).toBe('warm');
  });

  it('stops listening when it is destroyed', () => {
    const { service } = setup();

    TestBed.resetTestingModule();
    announce(KEY, 'oled');

    expect(service.theme()).toBe('warm');
  });
});
