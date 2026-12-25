// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  KC_BAR_DOCK_HOME,
  clampBarDockOffset,
  dockOffsetOf,
  dockOffsetValue,
  dockOverlayPlacementOf,
  isBarDockHome,
  isClientWindowPath,
  shiftBarDockRect,
} from './kc-bar-dock-position.helper';

const BOUNDS = { left: 100, top: 65, right: 1280, bottom: 776 };
const ROW = { left: 250, top: 700, right: 1130, bottom: 760 };

describe('kc-bar-dock position helper', () => {
  it('keeps the row inside the bounds on every side and rounds to whole pixels', () => {
    expect(clampBarDockOffset({ x: 10.4, y: -20.6 }, ROW, BOUNDS)).toEqual({ x: 10, y: -21 });
    expect(clampBarDockOffset({ x: -5000, y: -5000 }, ROW, BOUNDS)).toEqual({ x: -150, y: -635 });
    expect(clampBarDockOffset({ x: 5000, y: 5000 }, ROW, BOUNDS)).toEqual({ x: 150, y: 16 });
  });

  it('keeps the top left corner visible when the row is larger than the free area, and ignores a broken number', () => {
    expect(clampBarDockOffset({ x: 50, y: 0 }, { left: 0, top: 0, right: 500, bottom: 10 }, { left: 10, top: 0, right: 410, bottom: 100 })).toEqual({ x: 10, y: 0 });
    expect(clampBarDockOffset({ x: Number.NaN, y: Number.POSITIVE_INFINITY }, ROW, BOUNDS)).toEqual({ x: 0, y: 0 });
  });

  it('reads and writes the stored text "x,y" and takes anything else as the default place', () => {
    expect(dockOffsetOf('-12,34')).toEqual({ x: -12, y: 34 });
    expect(dockOffsetValue({ x: -12.4, y: 34.6 })).toBe('-12,35');
    for (const broken of [null, '', 'a,b', '1.5,2', '1,2,3', '99999999999999999999,1']) {
      expect(dockOffsetOf(broken)).toEqual(KC_BAR_DOCK_HOME);
    }
    expect(isBarDockHome({ x: 0, y: 0 })).toBe(true);
    expect(isBarDockHome({ x: 0, y: 1 })).toBe(false);
  });

  it('shifts a rectangle and puts the overlay on the side with more room', () => {
    expect(shiftBarDockRect(ROW, { x: 1, y: -2 })).toEqual({ left: 251, top: 698, right: 1131, bottom: 758 });
    expect(dockOverlayPlacementOf(ROW, BOUNDS)).toEqual({ side: 'above', space: 635 });
    expect(dockOverlayPlacementOf({ ...ROW, top: 80, bottom: 140 }, BOUNDS)).toEqual({ side: 'below', space: 636 });
  });

  it('names the pages the client shows in windows of its own, with and without query, and nothing else', () => {
    for (const path of ['/bar', '/panel', '/bar?order=1', '/panel#x', '/bar/', 'bar']) {
      expect(isClientWindowPath(path), path).toBe(true);
    }
    for (const path of ['', '/', '/barbecue', '/settings/bar', '/w?order=/bar']) {
      expect(isClientWindowPath(path), path).toBe(false);
    }
  });
});
