// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { OwnerPreferences } from './owner-preferences.interface';
import { DataPreferencesService } from './data-preferences.service';

const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('DataPreferencesService', () => {
  let service: DataPreferencesService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig()] });
    service = TestBed.inject(DataPreferencesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the stored preferences with GET /api/preferences', () => {
    let preferences: OwnerPreferences | undefined;
    service.get().subscribe((value) => (preferences = value));

    http.expectOne({ method: 'GET', url: '/api/preferences' }).flush({ theme: 'dark', language: null });

    expect(preferences).toEqual({ theme: 'dark', language: null });
  });

  it('writes the theme alone with PUT /api/preferences/theme', () => {
    service.updateTheme({ theme: 'oled' }).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/preferences/theme' });
    expect(request.request.body).toEqual({ theme: 'oled' });
    request.flush(null, NO_CONTENT);
  });

  it('writes the language alone with PUT /api/preferences/language', () => {
    service.updateLanguage({ language: 'it' }).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/preferences/language' });
    expect(request.request.body).toEqual({ language: 'it' });
    request.flush(null, NO_CONTENT);
  });
});
