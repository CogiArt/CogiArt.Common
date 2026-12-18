// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatRemaining, remainingSeconds } from './remaining-time.helper';

describe('remaining time of a pairing code', () => {
  it('counts whole seconds and never below zero', () => {
    const expires = '2026-12-18T09:10:00Z';
    expect(remainingSeconds(expires, Date.parse('2026-12-18T09:00:00.500Z'))).toBe(599);
    expect(remainingSeconds(expires, Date.parse('2026-12-18T09:11:00Z'))).toBe(0);
  });

  it('shows minutes and two-digit seconds', () => {
    expect(formatRemaining(599)).toBe('9:59');
    expect(formatRemaining(5)).toBe('0:05');
  });
});
