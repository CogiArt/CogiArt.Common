// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The injection tokens through which an including app configures the library (set them with provideKlacksCommon).
 * KC_STORAGE_PREFIX - prefix of the browser storage keys, e.g. "app." gives "app.theme"
 * KC_APP_NAME - the app's name, filled into the library texts that name the app
 * KC_SUPPORTED_LANGUAGES - the UI languages the app offers (defaults to all four)
 * KC_FALLBACK_LANGUAGE - the UI language used when neither the stored nor the browser language is supported (defaults to
 *   English if supported, else the first supported language)
 * KC_API_BASE - base path of the API routes (defaults to "/api")
 * KC_NOTIFIER - shows an error text (and, if the app offers it, a confirmation) by its i18n key; the library calls it itself
 * KC_LANGUAGE_HOOKS - optional; told after the owner chose a UI language
 * KC_EXPLANATION_EXTRAS - optional; a component the app adds to the library's explanations (inputs: KcExplanationExtrasInputs)
 * KC_MIC_PERMISSION_RESET - optional; resets the microphone permission of the app's window (e.g. a desktop shell); the microphone
 *   test offers it only when the app provides it
 * KC_SPEECH_INPUT_HOOKS - optional; told before a recording of the speech input starts
 * KC_SPEECH_SETTINGS_OPENER - optional; opens the app's speech settings (where the recognition model is chosen); the hint that the
 *   local speech service is not reachable offers it as a button only when the app provides it
 * KC_SPOKEN_TOKEN_PREFIXES - the prefixes of the app's tokens whose digits the voice must never speak apart from them (defaults to
 *   none)
 * KC_DIALOG_OPENER - opens the library's dialogs (defaults to openKcDialog over NgbModal: no dismiss while the dialog is busy, and
 *   the dialog ends with its opener); an app may wrap it, e.g. to let every dismiss through once its session has ended
 * KC_LLM_HOOKS - told after an AI setup step (defaults to doing nothing)
 * KC_LLM_WEB_SEARCH - the names of the providers whose web search the app uses for the provider discovery, shown in its texts;
 *   empty (the default) means the app offers no web search
 * KC_ERROR_HANDLED_BY_APP - optional (kc-error-handled-by-app.ts); errors the app handles itself get no library text or toast
 */
import { inject, InjectionToken, Type } from '@angular/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { KcDialogOpener } from './dialog/kc-dialog-opener.interface';
import { openKcDialog } from './dialog/open-kc-dialog.helper';
import { KcLlmHooks } from './kc-llm-hooks.interface';
import { KcLanguageHooks } from './kc-language-hooks.interface';
import { KcSpeechInputHooks } from './kc-speech-input-hooks.interface';
import { KcNotifier } from './kc-notifier.interface';
import { UiLanguage } from './ui-language.type';
import { DEFAULT_LANGUAGE, UI_LANGUAGES } from './ui-languages.constants';

const DEFAULT_API_BASE = '/api';

export const KC_STORAGE_PREFIX = new InjectionToken<string>('KC_STORAGE_PREFIX');
export const KC_APP_NAME = new InjectionToken<string>('KC_APP_NAME');
export const KC_SUPPORTED_LANGUAGES = new InjectionToken<readonly UiLanguage[]>('KC_SUPPORTED_LANGUAGES', {
  providedIn: 'root',
  factory: () => UI_LANGUAGES,
});
export const KC_FALLBACK_LANGUAGE = new InjectionToken<UiLanguage>('KC_FALLBACK_LANGUAGE', {
  providedIn: 'root',
  factory: () => {
    const languages = inject(KC_SUPPORTED_LANGUAGES);
    return languages.includes(DEFAULT_LANGUAGE) ? DEFAULT_LANGUAGE : languages[0];
  },
});
export const KC_API_BASE = new InjectionToken<string>('KC_API_BASE', { providedIn: 'root', factory: () => DEFAULT_API_BASE });
export const KC_NOTIFIER = new InjectionToken<KcNotifier>('KC_NOTIFIER');
export const KC_LANGUAGE_HOOKS = new InjectionToken<KcLanguageHooks>('KC_LANGUAGE_HOOKS');
export const KC_EXPLANATION_EXTRAS = new InjectionToken<Type<unknown>>('KC_EXPLANATION_EXTRAS');
export const KC_MIC_PERMISSION_RESET = new InjectionToken<() => Promise<void>>('KC_MIC_PERMISSION_RESET');
export const KC_SPEECH_INPUT_HOOKS = new InjectionToken<KcSpeechInputHooks>('KC_SPEECH_INPUT_HOOKS');
export const KC_SPEECH_SETTINGS_OPENER = new InjectionToken<() => void>('KC_SPEECH_SETTINGS_OPENER');
export const KC_SPOKEN_TOKEN_PREFIXES = new InjectionToken<readonly string[]>('KC_SPOKEN_TOKEN_PREFIXES', {
  providedIn: 'root',
  factory: () => [],
});
export const KC_DIALOG_OPENER = new InjectionToken<KcDialogOpener>('KC_DIALOG_OPENER', {
  providedIn: 'root',
  factory: (): KcDialogOpener => {
    const modal = inject(NgbModal);
    return { open: (component, options) => openKcDialog(modal, component, options) };
  },
});
export const KC_LLM_HOOKS = new InjectionToken<KcLlmHooks>('KC_LLM_HOOKS', {
  providedIn: 'root',
  factory: (): KcLlmHooks => ({ afterAiStep: () => undefined }),
});
export const KC_LLM_WEB_SEARCH = new InjectionToken<readonly string[]>('KC_LLM_WEB_SEARCH', { providedIn: 'root', factory: () => [] });
