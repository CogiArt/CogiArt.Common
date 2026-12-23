// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { parseShellMessage } from './parse-shell-message.helper';

const item = '0f1e2d3c-4b5a-6978-8796-a5b4c3d2e1f0';
const message = { kc: 2, type: 'open', page: 'item', section: 'write', item };

describe('parseShellMessage and a jump to an entry', () => {
  it('reads it without a top', () => {
    expect(parseShellMessage(message)).toEqual({ type: 'open', page: 'item', section: 'write', item });
  });

  it.each([[undefined], [7], [''], ['0F1E2D3C-4B5A-6978-8796-A5B4C3D2E1F0'], [`${item}\n`], ['../x']])('drops the identifier %s', (broken) => {
    expect(parseShellMessage({ ...message, item: broken })).toBeNull();
  });
});
