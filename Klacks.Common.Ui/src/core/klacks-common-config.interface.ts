// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Type } from '@angular/core';
import { KcLanguageHooks } from './kc-language-hooks.interface';
import { KcNotifier } from './kc-notifier.interface';
import { UiLanguage } from './ui-language.type';

export interface KlacksCommonConfig {
  readonly storagePrefix: string;
  readonly appName: string;
  readonly supportedLanguages: readonly UiLanguage[];
  readonly apiBase?: string;
  readonly notifier: KcNotifier;
  readonly languageHooks?: KcLanguageHooks;
  readonly explanationExtras?: Type<unknown>;
}
