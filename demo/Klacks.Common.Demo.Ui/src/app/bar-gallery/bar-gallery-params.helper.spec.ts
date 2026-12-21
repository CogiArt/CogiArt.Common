// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { parseBarGalleryParams } from './bar-gallery-params.helper';

describe('parseBarGalleryParams', () => {
  it('is inactive without the page parameter', () => {
    expect(parseBarGalleryParams('').active).toBe(false);
    expect(parseBarGalleryParams('?page=settings').active).toBe(false);
  });

  it('is active for the bar gallery page, light and without the hint by default', () => {
    expect(parseBarGalleryParams('?page=bar-gallery')).toEqual({ active: true, theme: 'light', hint: false });
  });

  it('reads the theme and the hint flag', () => {
    expect(parseBarGalleryParams('?page=bar-gallery&theme=dark&hint=1')).toEqual({ active: true, theme: 'dark', hint: true });
  });

  it('falls back to light for an unknown theme and to no hint for any other hint value', () => {
    expect(parseBarGalleryParams('?page=bar-gallery&theme=neon&hint=yes')).toEqual({ active: true, theme: 'light', hint: false });
  });
});
