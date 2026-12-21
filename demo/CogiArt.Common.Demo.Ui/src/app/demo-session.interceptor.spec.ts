// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SessionStateService } from '@cogiart/common/auth';
import { of } from 'rxjs';
import { demoSessionInterceptor } from './demo-session.interceptor';

describe('demoSessionInterceptor', () => {
  it('loads the session state again after a 401 of a page call, but not after a 401 of a session route', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([demoSessionInterceptor])), provideHttpClientTesting()],
    });
    const load = vi.spyOn(TestBed.inject(SessionStateService), 'load').mockReturnValue(of(null));
    const http = TestBed.inject(HttpClient);
    const backend = TestBed.inject(HttpTestingController);

    http.get('/api/preferences').subscribe({ error: () => undefined });
    backend.expectOne('/api/preferences').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(load).toHaveBeenCalledTimes(1);

    http.post('/api/session/login', {}).subscribe({ error: () => undefined });
    backend.expectOne('/api/session/login').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(load).toHaveBeenCalledTimes(1);
    backend.verify();
  });
});