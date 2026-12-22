// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { kcCutText } from './kc-bar-cut-text.helper';

describe('kcCutText', () => {
  it.each([
    ['a short text', 'abc', 5, 'abc'],
    ['a text of exactly the limit', 'abc', 3, 'abc'],
    ['plain text', 'abcdef', 3, 'abc'],
    ['a pair across the limit', 'ab\u{1F600}', 3, 'ab'],
    ['a pair ending at the limit', 'ab\u{1F600}c', 4, 'ab\u{1F600}'],
    ['a limit of zero', 'abc', 0, ''],
    ['a negative limit', 'abc', -1, ''],
  ])('cuts %s', (_name, text, limit, expected) => {
    expect(kcCutText(text, limit)).toBe(expected);
  });
});
