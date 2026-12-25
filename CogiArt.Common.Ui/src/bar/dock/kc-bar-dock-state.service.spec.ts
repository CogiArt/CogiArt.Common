// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { KcBarDockCollapseService } from './kc-bar-dock-collapse.service';
import { KcBarDockPositionService } from './kc-bar-dock-position.service';

const OFFSET_KEY = 'app.assistant-bar-offset';
const COLLAPSED_KEY = 'app.assistant-bar-collapsed';

describe('kc-bar-dock state', () => {
  const start = (): void => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [kcTestConfig({ storagePrefix: 'app.' })] });
  };
  const position = (): KcBarDockPositionService => TestBed.inject(KcBarDockPositionService);
  const collapse = (): KcBarDockCollapseService => TestBed.inject(KcBarDockCollapseService);

  beforeEach(() => {
    globalThis.localStorage.clear();
    start();
  });
  afterEach(() => globalThis.localStorage.clear());

  it('starts at the default place, unfolded, and stores nothing', () => {
    expect(position().offset()).toEqual({ x: 0, y: 0 });
    expect(collapse().collapsed()).toBe(false);
    expect(globalThis.localStorage.length).toBe(0);
  });

  it('stores the place only on commit, under the app prefix, and keeps it for the next start', () => {
    position().moveTo({ x: 5, y: -6 });
    expect(globalThis.localStorage.getItem(OFFSET_KEY)).toBeNull();
    position().commit();
    expect(globalThis.localStorage.getItem(OFFSET_KEY)).toBe('5,-6');

    start();

    expect(position().offset()).toEqual({ x: 5, y: -6 });
  });

  it('forgets the place when it is committed at home or reset', () => {
    position().moveTo({ x: 5, y: -6 });
    position().commit();
    position().moveTo({ x: 0, y: 0 });
    position().commit();
    expect(globalThis.localStorage.getItem(OFFSET_KEY)).toBeNull();

    position().moveTo({ x: 1, y: 1 });
    position().commit();
    position().reset();
    expect(position().offset()).toEqual({ x: 0, y: 0 });
    expect(globalThis.localStorage.getItem(OFFSET_KEY)).toBeNull();
  });

  it('stores only the folded state and keeps it for the next start', () => {
    collapse().collapse();
    expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBe('collapsed');

    start();
    expect(collapse().collapsed()).toBe(true);
    collapse().expand();

    expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBeNull();
  });
});
