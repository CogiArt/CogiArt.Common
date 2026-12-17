// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Registers the app's configuration of the library in one call; optional ports the app leaves out are simply not provided.
 * @param config - Storage prefix, app name, supported languages, API base, notifier and the optional hooks
 */
import { EnvironmentProviders, makeEnvironmentProviders, Provider } from '@angular/core';
import { KlacksCommonConfig } from './klacks-common-config.interface';
import {
  KC_API_BASE,
  KC_APP_NAME,
  KC_EXPLANATION_EXTRAS,
  KC_LANGUAGE_HOOKS,
  KC_NOTIFIER,
  KC_STORAGE_PREFIX,
  KC_SUPPORTED_LANGUAGES,
} from './kc-tokens';

export function provideKlacksCommon(config: KlacksCommonConfig): EnvironmentProviders {
  const providers: Provider[] = [
    { provide: KC_STORAGE_PREFIX, useValue: config.storagePrefix },
    { provide: KC_APP_NAME, useValue: config.appName },
    { provide: KC_SUPPORTED_LANGUAGES, useValue: config.supportedLanguages },
    { provide: KC_NOTIFIER, useValue: config.notifier },
  ];
  if (config.apiBase !== undefined) providers.push({ provide: KC_API_BASE, useValue: config.apiBase });
  if (config.languageHooks) providers.push({ provide: KC_LANGUAGE_HOOKS, useValue: config.languageHooks });
  if (config.explanationExtras) providers.push({ provide: KC_EXPLANATION_EXTRAS, useValue: config.explanationExtras });
  return makeEnvironmentProviders(providers);
}
