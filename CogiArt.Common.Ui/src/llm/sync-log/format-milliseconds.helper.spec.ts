// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatMilliseconds } from './format-milliseconds.helper';

describe('formatMilliseconds', () => {
  it('shows less than a second in milliseconds and the rest in seconds with at most one decimal', () => {
    expect(formatMilliseconds(250, 'en')).toMatch(/^250\s?ms$/);
    expect(formatMilliseconds(0, 'en')).toMatch(/^0\s?ms$/);
    expect(formatMilliseconds(999, 'en')).toMatch(/^999\s?ms$/);
    expect(formatMilliseconds(1000, 'en')).toMatch(/^1\s?sec$/);
    expect(formatMilliseconds(2540, 'en')).toMatch(/^2\.5\s?sec$/);
    expect(formatMilliseconds(15000, 'en')).toMatch(/^15\s?sec$/);
  });

  it('uses the digit signs of the language', () => {
    expect(formatMilliseconds(2540, 'de')).toMatch(/^2,5\s?Sek\.$/);
  });
});
