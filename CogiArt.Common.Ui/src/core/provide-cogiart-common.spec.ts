// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { inject, Injectable, InjectionToken } from '@angular/core';
import { FaConfig } from '@fortawesome/angular-fontawesome';
import { TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { KcNotifier } from './kc-notifier.interface';
import {
  KC_API_BASE,
  KC_APP_NAME,
  KC_EXPLANATION_EXTRAS,
  KC_FALLBACK_LANGUAGE,
  KC_LANGUAGE_HOOKS,
  KC_LLM_HOOKS,
  KC_LLM_WEB_SEARCH,
  KC_MIC_PERMISSION_RESET,
  KC_NOTIFIER,
  KC_SPEECH_INPUT_HOOKS,
  KC_SPEECH_SETTINGS_OPENER,
  KC_SPOKEN_TOKEN_PREFIXES,
  KC_STORAGE_PREFIX,
  KC_SUPPORTED_LANGUAGES,
} from './kc-tokens';
import { provideCogiArtCommon } from './provide-cogiart-common';
import { UI_LANGUAGES } from './ui-languages.constants';

const TOAST_PREFIX = new InjectionToken<string>('TOAST_PREFIX');

@Injectable({ providedIn: 'root' })
class AppToast implements KcNotifier {
  readonly prefix = inject(TOAST_PREFIX);
  readonly shown: string[] = [];

  error(textKey: string): void {
    this.shown.push(`${this.prefix}${textKey}`);
  }
}

describe('provideCogiArtCommon', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('provides the given values and leaves the optional ports out when the app gives none', () => {
    TestBed.configureTestingModule({ providers: [kcTestConfig({ supportedLanguages: ['de', 'en'] })] });

    expect(TestBed.inject(KC_STORAGE_PREFIX)).toBe('test.');
    expect(TestBed.inject(KC_APP_NAME)).toBe('TestApp');
    expect(TestBed.inject(KC_SUPPORTED_LANGUAGES)).toEqual(['de', 'en']);
    expect(TestBed.inject(KC_API_BASE)).toBe('/api');
    expect(TestBed.inject(KC_LANGUAGE_HOOKS, null, { optional: true })).toBeNull();
    expect(TestBed.inject(KC_EXPLANATION_EXTRAS, null, { optional: true })).toBeNull();
    expect(TestBed.inject(KC_MIC_PERMISSION_RESET, null, { optional: true })).toBeNull();
    expect(TestBed.inject(KC_SPEECH_INPUT_HOOKS, null, { optional: true })).toBeNull();
    expect(TestBed.inject(KC_SPEECH_SETTINGS_OPENER, null, { optional: true })).toBeNull();
  });

  it('provides the speech settings opener when the app gives it', () => {
    const openSpeechSettings = vi.fn();
    TestBed.configureTestingModule({ providers: [kcTestConfig({ openSpeechSettings })] });

    expect(TestBed.inject(KC_SPEECH_SETTINGS_OPENER)).toBe(openSpeechSettings);
  });

  it('provides the microphone permission reset and the speech input hooks when the app gives them', () => {
    const micPermissionReset = vi.fn(async () => undefined);
    const speechInputHooks = { beforeRecording: vi.fn() };
    TestBed.configureTestingModule({ providers: [kcTestConfig({ micPermissionReset, speechInputHooks })] });

    expect(TestBed.inject(KC_MIC_PERMISSION_RESET)).toBe(micPermissionReset);
    expect(TestBed.inject(KC_SPEECH_INPUT_HOOKS)).toBe(speechInputHooks);
  });

  it('provides the API base and the language hooks when the app gives them', () => {
    const hooks = { changed: vi.fn() };
    TestBed.configureTestingModule({ providers: [kcTestConfig({ apiBase: '/backend', languageHooks: hooks })] });

    expect(TestBed.inject(KC_API_BASE)).toBe('/backend');
    expect(TestBed.inject(KC_LANGUAGE_HOOKS)).toBe(hooks);
  });

  it('offers all four languages and falls back to English when nothing is configured', () => {
    expect(TestBed.inject(KC_SUPPORTED_LANGUAGES)).toEqual(UI_LANGUAGES);
    expect(TestBed.inject(KC_FALLBACK_LANGUAGE)).toBe('en');
  });

  it('takes a notifier given as a value', () => {
    const notifier = { error: vi.fn() };
    TestBed.configureTestingModule({ providers: [kcTestConfig({ notifier })] });

    expect(TestBed.inject(KC_NOTIFIER)).toBe(notifier);
  });

  it('takes a notifier given as a class, builds it with DI and shares the instance the app injects', () => {
    TestBed.configureTestingModule({ providers: [{ provide: TOAST_PREFIX, useValue: '!' }, kcTestConfig({ notifier: AppToast })] });

    TestBed.inject(KC_NOTIFIER).error('some.key');

    expect(TestBed.inject(AppToast).shown).toEqual(['!some.key']);
  });

  it('takes a notifier given as a factory that runs in the injection context', () => {
    TestBed.configureTestingModule({
      providers: [{ provide: TOAST_PREFIX, useValue: '?' }, kcTestConfig({ notifier: { useFactory: () => inject(AppToast) } })],
    });

    TestBed.inject(KC_NOTIFIER).error('other.key');

    expect(TestBed.inject(AppToast).shown).toEqual(['?other.key']);
  });

  it.each([
    [['de', 'en'], 'en'],
    [['it', 'de'], 'it'],
  ] as const)('falls back to English if offered, else to the first language (%j gives %s)', (supportedLanguages, expected) => {
    TestBed.configureTestingModule({ providers: [kcTestConfig({ supportedLanguages })] });

    expect(TestBed.inject(KC_FALLBACK_LANGUAGE)).toBe(expected);
  });

  it('takes the fallback language the app gives', () => {
    TestBed.configureTestingModule({ providers: [kcTestConfig({ supportedLanguages: ['de', 'en'], fallbackLanguage: 'de' })] });

    expect(TestBed.inject(KC_FALLBACK_LANGUAGE)).toBe('de');
  });

  it('refuses a fallback language the app does not support, when the providers are built', () => {
    expect(() =>
      provideCogiArtCommon({
        storagePrefix: 'x.',
        appName: 'X',
        supportedLanguages: ['de', 'en'],
        fallbackLanguage: 'fr',
        notifier: { error: vi.fn() },
      }),
    ).toThrowError(/fallbackLanguage "fr" is not one of the supported languages \(de, en\)/);
  });
  it('provideCogiArtCommon_gives_an_empty_prefix_list_by_default_and_the_app_list_when_given', () => {
    TestBed.configureTestingModule({ providers: [kcTestConfig()] });
    expect(TestBed.inject(KC_SPOKEN_TOKEN_PREFIXES)).toEqual([]);

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [kcTestConfig({ spokenTokenPrefixes: ['NAME', 'MAIL'] })] });
    expect(TestBed.inject(KC_SPOKEN_TOKEN_PREFIXES)).toEqual(['NAME', 'MAIL']);
  });
  it('without llmHooks afterAiStep does nothing', () => {
    TestBed.configureTestingModule({ providers: [kcTestConfig()] });

    expect(() => TestBed.inject(KC_LLM_HOOKS).afterAiStep()).not.toThrow();
  });

  it('llmWebSearch defaults to no provider, so no web search is offered', () => {
    TestBed.configureTestingModule({ providers: [kcTestConfig()] });

    expect(TestBed.inject(KC_LLM_WEB_SEARCH)).toEqual([]);
  });

  it('provides the LLM hooks and the web search switch when the app gives them', () => {
    const llmHooks = { afterAiStep: vi.fn() };
    TestBed.configureTestingModule({ providers: [kcTestConfig({ llmHooks, llmWebSearch: ['Alpha AI', 'Beta AI'] })] });

    TestBed.inject(KC_LLM_HOOKS).afterAiStep();

    expect(llmHooks.afterAiStep).toHaveBeenCalledTimes(1);
    expect(TestBed.inject(KC_LLM_WEB_SEARCH)).toEqual(['Alpha AI', 'Beta AI']);
  });
});

describe('provideCogiArtCommon and a strict content security policy', () => {
  it('does not let Font Awesome write style elements', () => {
    TestBed.configureTestingModule({ providers: [kcTestConfig()] });

    expect(TestBed.inject(FaConfig).autoAddCss).toBe(false);
  });
});
