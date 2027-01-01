// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Registers the app's configuration of the library in one call; optional ports the app leaves out are simply not provided.
 * It throws at once when the fallback language is not one of the supported languages. In a page that loaded a main script it also
 * starts KcPageUpdateService, which loads the page again after an update; kcPageHoldInterceptor keeps it from doing so while a request
 * of HttpClient is under way, without a line of the app. What is typed on the page is noted, so a reload can tell it from stored text.
 * @param config - Storage prefix, app name, supported and fallback languages, API base, notifier and the optional hooks and ports
 */
import { DOCUMENT } from '@angular/common';
// Angular's own token for interceptors a library adds from the root; private, so kc-page-update.spec.ts proves it still works.
import { ɵHTTP_ROOT_INTERCEPTOR_FNS as HTTP_ROOT_INTERCEPTOR_FNS } from '@angular/common/http';
import { FaConfig } from '@fortawesome/angular-fontawesome';
import { DestroyRef, EnvironmentProviders, makeEnvironmentProviders, NgZone, provideEnvironmentInitializer, inject, Provider } from '@angular/core';
import { KC_ERROR_HANDLED_BY_APP } from './kc-error-handled-by-app';
import { KcNotifierSource } from './kc-notifier-source.type';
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
import { kcPageHoldInterceptor } from './page-update/kc-page-hold.interceptor';
import { kcMainScriptUrl } from './page-update/kc-main-script-url.helper';
import { KcPageUpdateService } from './page-update/kc-page-update.service';
import { kcNoteTyping } from './page-update/kc-typed-fields.helper';
import { unsupportedFallbackLanguageError } from './cogiart-common-config-errors.constants';
import { CogiArtCommonConfig } from './cogiart-common-config.interface';

export function provideCogiArtCommon(config: CogiArtCommonConfig): EnvironmentProviders {
  const providers: Provider[] = [
    { provide: KC_STORAGE_PREFIX, useValue: config.storagePrefix },
    { provide: KC_APP_NAME, useValue: config.appName },
    { provide: KC_SUPPORTED_LANGUAGES, useValue: config.supportedLanguages },
    ...notifierProviders(config.notifier),
    { provide: HTTP_ROOT_INTERCEPTOR_FNS, useValue: kcPageHoldInterceptor, multi: true },
  ];
  if (config.fallbackLanguage !== undefined) {
    if (!config.supportedLanguages.includes(config.fallbackLanguage)) {
      throw new Error(unsupportedFallbackLanguageError(config.fallbackLanguage, config.supportedLanguages));
    }
    providers.push({ provide: KC_FALLBACK_LANGUAGE, useValue: config.fallbackLanguage });
  }
  if (config.apiBase !== undefined) providers.push({ provide: KC_API_BASE, useValue: config.apiBase });
  if (config.languageHooks) providers.push({ provide: KC_LANGUAGE_HOOKS, useValue: config.languageHooks });
  if (config.explanationExtras) providers.push({ provide: KC_EXPLANATION_EXTRAS, useValue: config.explanationExtras });
  if (config.micPermissionReset) providers.push({ provide: KC_MIC_PERMISSION_RESET, useValue: config.micPermissionReset });
  if (config.speechInputHooks) providers.push({ provide: KC_SPEECH_INPUT_HOOKS, useValue: config.speechInputHooks });
  if (config.openSpeechSettings) providers.push({ provide: KC_SPEECH_SETTINGS_OPENER, useValue: config.openSpeechSettings });
  if (config.spokenTokenPrefixes) providers.push({ provide: KC_SPOKEN_TOKEN_PREFIXES, useValue: config.spokenTokenPrefixes });
  if (config.llmHooks) providers.push({ provide: KC_LLM_HOOKS, useValue: config.llmHooks });
  if (config.llmWebSearch !== undefined) providers.push({ provide: KC_LLM_WEB_SEARCH, useValue: config.llmWebSearch });
  if (config.errorHandledByApp) providers.push({ provide: KC_ERROR_HANDLED_BY_APP, useValue: config.errorHandledByApp });
  return makeEnvironmentProviders([
    providers,
    // A strict content security policy refuses injected style elements; kc-global.scss carries the rules instead.
    provideEnvironmentInitializer(() => {
      inject(FaConfig).autoAddCss = false;
      const document = inject(DOCUMENT);
      inject(DestroyRef).onDestroy(inject(NgZone).runOutsideAngular(() => kcNoteTyping(document)));
      if (kcMainScriptUrl(document, document.baseURI) !== null) inject(KcPageUpdateService).start();
    }),
  ]);
}

function notifierProviders(notifier: KcNotifierSource): Provider[] {
  if (typeof notifier === 'function') return [notifier, { provide: KC_NOTIFIER, useExisting: notifier }];
  if ('useFactory' in notifier) return [{ provide: KC_NOTIFIER, useFactory: notifier.useFactory }];
  return [{ provide: KC_NOTIFIER, useValue: notifier }];
}
