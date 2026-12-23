// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { parseFramePageParams } from './frame-page-params.helper';

describe('parseFramePageParams', () => {
  it('is inactive without the page parameter', () => {
    expect(parseFramePageParams('').active).toBe(false);
    expect(parseFramePageParams('?page=bar-gallery').active).toBe(false);
  });

  it('is active for the frame page, light and listening by default', () => {
    expect(parseFramePageParams('?page=frame')).toEqual({ active: true, theme: 'light', role: 'listen', parts: false, panelOpen: false, problem: false, concealed: false });
  });

  it('reads the theme and the role and falls back for unknown values', () => {
    expect(parseFramePageParams('?page=frame&theme=dark&role=write')).toEqual({ active: true, theme: 'dark', role: 'write', parts: false, panelOpen: false, problem: false, concealed: false });
    expect(parseFramePageParams('?page=frame&theme=neon&role=boss')).toEqual({ active: true, theme: 'light', role: 'listen', parts: false, panelOpen: false, problem: false, concealed: false });
  });

  it('shows the problem state of the bell when asked', () => {
    expect(parseFramePageParams('?page=frame&problem=on')).toMatchObject({ problem: true });
  });

  it('conceals search and filter only when asked', () => {
    expect(parseFramePageParams('?page=frame&concealed=on')).toMatchObject({ concealed: true });
  });

  it('switches the own header parts on and opens the panel only when asked', () => {
    expect(parseFramePageParams('?page=frame&parts=on')).toMatchObject({ parts: true, panelOpen: false, problem: false, concealed: false });
    expect(parseFramePageParams('?page=frame&parts=on&panel=open')).toMatchObject({ parts: true, panelOpen: true, problem: false, concealed: false });
  });
});
