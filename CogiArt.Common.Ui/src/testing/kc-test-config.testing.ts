// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The library configuration specs use: storage prefix "test.", the stand-in app name, all four languages and a notifier spy;
 * a spec overrides single fields, e.g. supportedLanguages.
 */
import { EnvironmentProviders } from '@angular/core';
import { CogiArtCommonConfig, provideCogiArtCommon, UI_LANGUAGES } from '../core';
import { TEST_APP_NAME } from './kc-translation.testing';

export const TEST_STORAGE_PREFIX = 'test.';

export const kcTestConfig = (overrides: Partial<CogiArtCommonConfig> = {}): EnvironmentProviders =>
  provideCogiArtCommon({
    storagePrefix: TEST_STORAGE_PREFIX,
    appName: TEST_APP_NAME,
    supportedLanguages: UI_LANGUAGES,
    notifier: { error: vi.fn() },
    ...overrides,
  });
