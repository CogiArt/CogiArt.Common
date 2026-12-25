// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shared set-up of the Auth card specs: the test module with the HttpClient testing backend, translations (English) and the test
 * configuration with a notifier spy, and a session state answer.
 */
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { EnvironmentProviders, Provider, Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Mock } from 'vitest';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { SessionState } from './session-state.interface';

export const SESSION_URL = '/api/session';

export const SIGNED_OUT: SessionState = {
  state: 'SignedOut',
  passwordMinLength: 12,
  passwordMaxLength: 128,
  setupCodeRequired: false,
  secondFactorRequired: false,
  passkeysEnabled: false,
  serverMode: false,
};

export interface AuthTestContext {
  readonly http: HttpTestingController;
  readonly notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> };
}

export function configureAuthTest(component: Type<unknown>, extra: (Provider | EnvironmentProviders)[] = []): AuthTestContext {
  const notifier = { error: vi.fn<(textKey: string) => void>(), success: vi.fn<(textKey: string) => void>() };
  TestBed.configureTestingModule({
    imports: [component],
    providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({ notifier }), kcTestTranslation(), ...extra],
  });
  useEnglish();
  return { http: TestBed.inject(HttpTestingController), notifier };
}
