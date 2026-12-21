// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { mcpClientMenuPlacement } from './mcp-client-menu-placement.helper';
import { McpClientMenuBox } from './mcp-client-menu-box.interface';

const box = (left: number, top: number, right: number, bottom: number): McpClientMenuBox => ({ left, top, right, bottom });
const BOUNDS = box(0, 0, 256, 800);

describe('mcpClientMenuPlacement', () => {
  it('opens below and grows to the left from the right edge of the button when there is room', () => {
    expect(mcpClientMenuPlacement(box(220, 100, 250, 130), BOUNDS, { width: 200, height: 150 })).toEqual({
      horizontal: 'end',
      vertical: 'below',
      maxWidth: null,
    });
  });

  it('grows to the right from the left edge of the button when there is no room on the left', () => {
    expect(mcpClientMenuPlacement(box(10, 100, 40, 130), BOUNDS, { width: 200, height: 150 }).horizontal).toBe('start');
  });

  it('takes the wider side and caps the width when the menu fits on neither side', () => {
    expect(mcpClientMenuPlacement(box(150, 100, 180, 130), BOUNDS, { width: 240, height: 150 })).toEqual({
      horizontal: 'end',
      vertical: 'below',
      maxWidth: 180,
    });
    expect(mcpClientMenuPlacement(box(60, 100, 90, 130), BOUNDS, { width: 240, height: 150 })).toEqual({
      horizontal: 'start',
      vertical: 'below',
      maxWidth: 196,
    });
  });

  it('opens above when there is no room below but room above', () => {
    expect(mcpClientMenuPlacement(box(220, 700, 250, 730), BOUNDS, { width: 200, height: 150 }).vertical).toBe('above');
  });

  it('stays below when it fits on neither side vertically', () => {
    expect(mcpClientMenuPlacement(box(220, 100, 250, 130), box(0, 0, 256, 200), { width: 200, height: 150 }).vertical).toBe('below');
  });
});
