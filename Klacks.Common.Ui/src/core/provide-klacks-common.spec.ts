// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import {
  KC_API_BASE,
  KC_APP_NAME,
  KC_EXPLANATION_EXTRAS,
  KC_LANGUAGE_HOOKS,
  KC_STORAGE_PREFIX,
  KC_SUPPORTED_LANGUAGES,
} from './kc-tokens';
import { UI_LANGUAGES } from './ui-languages.constants';

describe('provideKlacksCommon', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('provides the given values and leaves the optional ports out when the app gives none', () => {
    TestBed.configureTestingModule({ providers: [kcTestConfig({ supportedLanguages: ['de', 'en'] })] });

    expect(TestBed.inject(KC_STORAGE_PREFIX)).toBe('test.');
    expect(TestBed.inject(KC_APP_NAME)).toBe('TestApp');
    expect(TestBed.inject(KC_SUPPORTED_LANGUAGES)).toEqual(['de', 'en']);
    expect(TestBed.inject(KC_API_BASE)).toBe('/api');
    expect(TestBed.inject(KC_LANGUAGE_HOOKS, null, { optional: true })).toBeNull();
    expect(TestBed.inject(KC_EXPLANATION_EXTRAS, null, { optional: true })).toBeNull();
  });

  it('provides the API base and the language hooks when the app gives them', () => {
    const hooks = { changed: vi.fn() };
    TestBed.configureTestingModule({ providers: [kcTestConfig({ apiBase: '/backend', languageHooks: hooks })] });

    expect(TestBed.inject(KC_API_BASE)).toBe('/backend');
    expect(TestBed.inject(KC_LANGUAGE_HOOKS)).toBe(hooks);
  });

  it('offers all four languages when nothing is configured', () => {
    expect(TestBed.inject(KC_SUPPORTED_LANGUAGES)).toEqual(UI_LANGUAGES);
  });
});
