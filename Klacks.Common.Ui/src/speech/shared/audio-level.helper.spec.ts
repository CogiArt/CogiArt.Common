// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { litBarCount, rmsOf } from './audio-level.helper';

const BARS = 10;

describe('audio level', () => {
  it('measures the root mean square of a block, and 0 for an empty block', () => {
    expect(rmsOf(new Float32Array([0.5, -0.5, 0.5, -0.5]))).toBeCloseTo(0.5, 6);
    expect(rmsOf(new Float32Array(0))).toBe(0);
    expect(rmsOf(new Float32Array(8))).toBe(0);
  });

  it('lights no bar for silence, some for a quiet voice and all for a loud block, in steps of decibels', () => {
    expect(litBarCount(0, BARS)).toBe(0);
    expect(litBarCount(0.0005, BARS)).toBe(0);
    expect(litBarCount(0.01, BARS)).toBe(4);
    expect(litBarCount(0.1, BARS)).toBe(8);
    expect(litBarCount(1, BARS)).toBe(BARS);
  });

  it('never goes below 0 or above the number of bars', () => {
    expect(litBarCount(-1, BARS)).toBe(0);
    expect(litBarCount(50, BARS)).toBe(BARS);
  });
});
