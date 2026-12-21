// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Type } from '@angular/core';
import { KcErrorHandledByApp } from './kc-error-handled-by-app';
import { KcLanguageHooks } from './kc-language-hooks.interface';
import { KcLlmHooks } from './kc-llm-hooks.interface';
import { KcNotifierSource } from './kc-notifier-source.type';
import { KcSpeechInputHooks } from './kc-speech-input-hooks.interface';
import { UiLanguage } from './ui-language.type';

export interface CogiArtCommonConfig {
  readonly storagePrefix: string;
  readonly appName: string;
  readonly supportedLanguages: readonly UiLanguage[];
  readonly fallbackLanguage?: UiLanguage;
  readonly apiBase?: string;
  readonly notifier: KcNotifierSource;
  readonly languageHooks?: KcLanguageHooks;
  readonly explanationExtras?: Type<unknown>;
  readonly micPermissionReset?: () => Promise<void>;
  readonly speechInputHooks?: KcSpeechInputHooks;
  readonly openSpeechSettings?: () => void;
  readonly spokenTokenPrefixes?: readonly string[];
  readonly llmHooks?: KcLlmHooks;
  readonly llmWebSearch?: readonly string[];
  readonly errorHandledByApp?: KcErrorHandledByApp;
}
