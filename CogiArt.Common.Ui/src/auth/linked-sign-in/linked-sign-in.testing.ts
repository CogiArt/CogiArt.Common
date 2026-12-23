// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Set-up of the shared sign-in specs: a stand-in client shell as the window of the document, the HttpClient testing backend and
 * the test translations. Specs run with fake timers, because the shell bridge says "listen" a moment after it started.
 */
import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { EnvironmentProviders, Provider } from '@angular/core';
import { documentWithShell, FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';

export const ORIGIN = 'http://127.0.0.1:5000';
export const START_URL = '/api/app-link/sign-in/start';
export const FINISH_URL = '/api/app-link/sign-in/finish';
export const APPROVE_URL = '/api/app-link/sign-in/approve';
export const SOURCE_URL = '/api/app-link/sign-in/source';
export const LISTEN = '/__shell/listen?contract=2';
export const ATTEMPT = 'attempt-1';
export const REQUEST = 'REQUEST_sentinel~1.a';
export const RELEASE = 'RELEASE_sentinel~2.b';
export const SILENT_ADDRESS = `/__shell/sign-in?mode=silent#${REQUEST}`;
export const VISIBLE_ADDRESS = `/__shell/sign-in?mode=visible#${REQUEST}`;

export interface LinkedSignInContext {
  readonly shell: FakeShell;
  readonly http: HttpTestingController;
}

export interface LinkedSignInShell {
  readonly contract?: number | null;
  readonly signIn?: boolean;
  readonly webview?: boolean;
}

export function configureLinkedSignIn(
  { contract = 2, signIn = true, webview = true }: LinkedSignInShell = {},
  providers: readonly (Provider | EnvironmentProviders)[] = [],
): LinkedSignInContext {
  const shell = fakeShell(contract, webview, undefined, undefined, signIn);
  Object.assign(shell.view['location'] as object, { href: `${ORIGIN}/` });
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: DOCUMENT, useValue: documentWithShell(shell) },
      kcTestConfig(),
      kcTestTranslation(),
      ...providers,
    ],
  });
  useEnglish();
  return { shell, http: TestBed.inject(HttpTestingController) };
}

export const tickShell = async (): Promise<void> => {
  await vi.advanceTimersByTimeAsync(1000);
};

export const answerStart = async (http: HttpTestingController): Promise<void> => {
  http.expectOne(START_URL).flush({ attemptId: ATTEMPT, request: REQUEST });
  await tickShell();
};

export const post = async (shell: FakeShell, message: Record<string, unknown>): Promise<void> => {
  shell.post({ kc: 2, ...message });
  await tickShell();
};

export const signInAddresses = (shell: FakeShell): string[] => shell.navigations.filter((url) => url !== LISTEN);
