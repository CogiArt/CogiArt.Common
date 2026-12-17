// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DEMO_REQUEST_HEADER, DEMO_REQUEST_HEADER_VALUE } from './demo.constants';
import { demoRequestInterceptor } from './demo-request.interceptor';

describe('demoRequestInterceptor', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([demoRequestInterceptor])), provideHttpClientTesting()],
    });
  });

  it('adds the demo request header to reads and writes', () => {
    const http = TestBed.inject(HttpClient);
    const backend = TestBed.inject(HttpTestingController);

    http.get('/api/preferences').subscribe();
    http.put('/api/preferences/theme', { theme: 'dark' }).subscribe();

    for (const request of [backend.expectOne({ method: 'GET' }), backend.expectOne({ method: 'PUT' })]) {
      expect(request.request.headers.get(DEMO_REQUEST_HEADER)).toBe(DEMO_REQUEST_HEADER_VALUE);
      request.flush(null);
    }
    backend.verify();
  });
});