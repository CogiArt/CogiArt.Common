// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { ApplicationInitStatus } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { KC_MCP_PUBLIC_BASE_URL } from '@cogiart/common/mcp';
import { appConfig } from './app.config';
import { DEMO_API_PUBLIC_URL, DEMO_REQUEST_HEADER, DEMO_REQUEST_HEADER_VALUE, DEMO_STORAGE_PREFIX } from './demo.constants';
import { DemoNotifier } from './demo-notifier';

describe('appConfig', () => {
  const start = async (): Promise<HttpTestingController> => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    await TestBed.inject(ApplicationInitStatus).donePromise;
    return TestBed.inject(HttpTestingController);
  };

  beforeEach(() => {
    localStorage.clear();
    localStorage.setItem(`${DEMO_STORAGE_PREFIX}language`, 'fr');
  });

  it('starts with the stored language, then loads the preferences from the server with the demo header and applies them', async () => {
    const backend = await start();

    expect(TestBed.inject(TranslateService).currentLang).toBe('fr');
    const load = backend.expectOne('/api/preferences');
    expect(load.request.headers.get(DEMO_REQUEST_HEADER)).toBe(DEMO_REQUEST_HEADER_VALUE);
    load.flush({ theme: 'warm', language: 'it' });

    expect(document.documentElement.getAttribute('data-theme')).toBe('warm');
    expect(localStorage.getItem(`${DEMO_STORAGE_PREFIX}language`)).toBe('it');
    await vi.waitFor(() => expect(TestBed.inject(TranslateService).currentLang).toBe('it'));
    backend.verify();
  });

  it('hands a failed load to the demo notifier through the library, without own wiring', async () => {
    const backend = await start();

    backend.expectOne('/api/preferences').flush(null, { status: 500, statusText: 'Server Error' });

    expect(TestBed.inject(DemoNotifier).message()).toBe('profile.settings.preferences-load-error');
  });

  it('gives the library the public address of the demo API for the connection examples of the MCP card', async () => {
    const backend = await start();

    expect(TestBed.inject(KC_MCP_PUBLIC_BASE_URL)).toBe(DEMO_API_PUBLIC_URL);
    expect(DEMO_API_PUBLIC_URL).toBe('http://localhost:5180');
    backend.expectOne('/api/preferences').flush(null, { status: 500, statusText: 'Server Error' });
    backend.verify();
  });
});
