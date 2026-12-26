// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_BACKGROUND_REQUEST } from '../../core/background/kc-background-request.token';
import { KcLinkedRefreshService } from '../../core/linked/kc-linked-refresh.service';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { KcLinkedWatchService } from './kc-linked-watch.service';

const URL = '/api/app-link/source/refresh';

describe('KcLinkedWatchService', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({})] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  it('asks nothing before the app starts it', () => {
    TestBed.inject(KcLinkedRefreshService).request();

    http.expectNone(URL);
  });

  it('asks at the start and when the window comes to the front, at most every 15 seconds', () => {
    const linked = TestBed.inject(KcLinkedRefreshService);
    TestBed.inject(KcLinkedWatchService).start();
    const first = http.expectOne({ method: 'POST', url: URL });
    expect(first.request.context.get(KC_BACKGROUND_REQUEST)).toBe(true);
    first.flush({ state: 'Active' });
    expect(linked.revision()).toBe(1);

    vi.advanceTimersByTime(14_000);
    window.dispatchEvent(new Event('focus'));
    http.expectNone(URL);

    vi.advanceTimersByTime(1_000);
    window.dispatchEvent(new Event('focus'));
    const second = http.expectOne(URL);
    expect(second.request.context.get(KC_BACKGROUND_REQUEST)).toBe(true);
    second.flush({ state: 'Active' });
    expect(linked.revision()).toBe(2);
  });

  it('asks nothing inside a frame around several apps', () => {
    TestBed.resetTestingModule().configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({}), { provide: KC_FRAME_OUTSIDE, useValue: {} }],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(KcLinkedWatchService).start();
    window.dispatchEvent(new Event('focus'));

    http.expectNone(URL);
  });
});
