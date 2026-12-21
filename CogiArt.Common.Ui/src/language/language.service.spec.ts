// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { PreferenceStorageService, UiLanguage } from '../core';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation } from '../testing/kc-translation.testing';
import { LanguageService } from './language.service';

describe('LanguageService', () => {
  const setup = (
    stored: string | null,
    browserLanguage: string,
    supportedLanguages?: readonly UiLanguage[],
    fallbackLanguage?: UiLanguage,
  ) => {
    vi.spyOn(navigator, 'language', 'get').mockReturnValue(browserLanguage);
    const storage = { read: vi.fn().mockReturnValue(stored), write: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        kcTestConfig({ ...(supportedLanguages ? { supportedLanguages } : {}), ...(fallbackLanguage ? { fallbackLanguage } : {}) }),
        { provide: PreferenceStorageService, useValue: storage },
        kcTestTranslation(),
      ],
    });
    return { storage, service: TestBed.inject(LanguageService), translate: TestBed.inject(TranslateService) };
  };

  afterEach(() => {
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('lang');
    TestBed.resetTestingModule();
  });

  it('prefers a stored German choice over an English browser and sets the lang attribute', () => {
    const { service } = setup('de', 'en-US');

    service.start();

    expect(service.language()).toBe('de');
    expect(document.documentElement.lang).toBe('de');
  });

  it('returns the load of the language file from start, so the app start can wait for it', () => {
    const { service } = setup('de', 'en-US');
    let texts: Record<string, string> | undefined;

    service.start().subscribe((value) => (texts = value as Record<string, string>));

    expect(texts?.['profile.settings.theme']).toBe('Farbschema');
  });

  it.each([
    ['de-CH', 'de'],
    ['fr-CH', 'fr'],
    ['it-CH', 'it'],
    ['es-ES', 'en'],
  ])('uses the browser language %s as %s when nothing is stored', (browser, expected) => {
    const { service } = setup(null, browser);

    expect(service.language()).toBe(expected);
  });

  it('ignores a stored value that is not a language', () => {
    const { service } = setup('xx', 'de-DE');

    expect(service.language()).toBe('de');
  });

  it('falls back to a supported language when the stored copy holds one the app does not offer, and writes nothing', () => {
    const { service, storage } = setup('fr', 'it-IT', ['de', 'en']);

    service.start();

    expect(service.language()).toBe('en');
    expect(storage.write).not.toHaveBeenCalled();
  });

  it('takes a supported browser language before English when the stored one is not offered', () => {
    const { service } = setup('fr', 'de-CH', ['de', 'en']);

    expect(service.language()).toBe('de');
  });

  it('takes the first supported language when the app offers no English', () => {
    const { service } = setup(null, 'es-ES', ['it', 'de']);

    expect(service.language()).toBe('it');
  });

  it('takes the configured fallback language when neither the stored nor the browser language is offered', () => {
    const { service, storage } = setup('fr', 'fr-CH', ['de', 'en'], 'de');

    service.start();

    expect(service.language()).toBe('de');
    expect(storage.write).not.toHaveBeenCalled();
  });

  it('still prefers a supported browser language over the configured fallback language', () => {
    const { service } = setup('fr', 'en-GB', ['de', 'en'], 'de');

    expect(service.language()).toBe('en');
  });

  it('tells which codes the app supports', () => {
    const { service } = setup(null, 'de-CH', ['de', 'en']);

    expect(service.supported('en')).toBe('en');
    expect(service.supported('fr')).toBeUndefined();
    expect(service.supported(null)).toBeUndefined();
  });

  it('stores the choice, switches the translations and updates the lang attribute on setLanguage', () => {
    const { service, storage, translate } = setup(null, 'de-DE');
    const use = vi.spyOn(translate, 'use');

    service.setLanguage('en');

    expect(storage.write).toHaveBeenCalledWith('language', 'en');
    expect(use).toHaveBeenCalledWith('en');
    expect(service.language()).toBe('en');
    expect(document.documentElement.lang).toBe('en');
  });

  it('falls back to the browser rule when the real storage throws on read', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    vi.spyOn(navigator, 'language', 'get').mockReturnValue('de-AT');
    TestBed.configureTestingModule({ providers: [kcTestConfig(), kcTestTranslation()] });

    expect(TestBed.inject(LanguageService).language()).toBe('de');
  });
});
