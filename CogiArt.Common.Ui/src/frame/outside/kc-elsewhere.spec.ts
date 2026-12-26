// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KC_ELSEWHERE_INTERVAL_MS, KcElsewhereService } from './kc-elsewhere.service';
import { KC_FRAME_OUTSIDE } from './kc-frame-outside.token';
import { KcFrontService } from './kc-front.service';

describe('KcElsewhereService', () => {
  let count: number;
  let visibility: DocumentVisibilityState;

  const start = (inFrame: boolean): void => {
    TestBed.configureTestingModule({ providers: inFrame ? [{ provide: KC_FRAME_OUTSIDE, useValue: {} }] : [] });
    TestBed.inject(KcElsewhereService).looks.subscribe(() => count++);
    TestBed.tick();
    vi.advanceTimersByTime(0);
  };

  beforeEach(() => {
    vi.useFakeTimers();
    count = 0;
    visibility = 'visible';
    vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it('never looks for an app that runs alone', () => {
    start(false);
    vi.advanceTimersByTime(KC_ELSEWHERE_INTERVAL_MS * 3);
    expect(count).toBe(0);
  });

  it('looks at once and again every few seconds, but not while the window is hidden', () => {
    start(true);
    expect(count).toBe(1);
    vi.advanceTimersByTime(KC_ELSEWHERE_INTERVAL_MS * 2);
    expect(count).toBe(3);
    visibility = 'hidden';
    vi.advanceTimersByTime(KC_ELSEWHERE_INTERVAL_MS * 2);
    expect(count).toBe(3);
  });

  it('stops behind another app and looks at once when it comes back', () => {
    start(true);
    TestBed.inject(KcFrontService).set(false);
    TestBed.tick();
    vi.advanceTimersByTime(KC_ELSEWHERE_INTERVAL_MS * 3);
    expect(count).toBe(1);
    TestBed.inject(KcFrontService).set(true);
    TestBed.tick();
    vi.advanceTimersByTime(0);
    expect(count).toBe(2);
  });
});
