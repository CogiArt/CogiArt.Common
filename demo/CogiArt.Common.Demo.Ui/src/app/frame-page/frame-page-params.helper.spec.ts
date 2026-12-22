// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { parseFramePageParams } from './frame-page-params.helper';

describe('parseFramePageParams', () => {
  it('is inactive without the page parameter', () => {
    expect(parseFramePageParams('').active).toBe(false);
    expect(parseFramePageParams('?page=bar-gallery').active).toBe(false);
  });

  it('is active for the frame page, light and listening by default', () => {
    expect(parseFramePageParams('?page=frame')).toEqual({ active: true, theme: 'light', role: 'listen' });
  });

  it('reads the theme and the role and falls back for unknown values', () => {
    expect(parseFramePageParams('?page=frame&theme=dark&role=write')).toEqual({ active: true, theme: 'dark', role: 'write' });
    expect(parseFramePageParams('?page=frame&theme=neon&role=boss')).toEqual({ active: true, theme: 'light', role: 'listen' });
  });
});
