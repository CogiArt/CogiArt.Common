// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import * as core from '../index';
import { kcBackgroundContext } from './kc-background-context.helper';
import { KC_BACKGROUND_REQUEST } from './kc-background-request.token';
import { kcBackgroundInterceptor } from './kc-background.interceptor';

describe('background requests', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([kcBackgroundInterceptor])), provideHttpClientTesting()] });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });
  afterEach(() => backend.verify());

  it('carries the header only when the request is marked', () => {
    http.get('/api/a', { context: kcBackgroundContext() }).subscribe();
    http.get('/api/b', { context: kcBackgroundContext(false) }).subscribe();
    http.post('/api/c', null).subscribe();

    expect(backend.expectOne('/api/a').request.headers.get('X-Kc-Background')).toBe('1');
    expect(backend.expectOne('/api/b').request.headers.has('X-Kc-Background')).toBe(false);
    expect(backend.expectOne('/api/c').request.headers.has('X-Kc-Background')).toBe(false);
  });

  it('is exported, so apps register the interceptor and mark their own queries', () => {
    expect([core.kcBackgroundInterceptor, core.kcBackgroundContext, core.KC_BACKGROUND_REQUEST]).toEqual([
      kcBackgroundInterceptor,
      kcBackgroundContext,
      KC_BACKGROUND_REQUEST,
    ]);
  });
});
