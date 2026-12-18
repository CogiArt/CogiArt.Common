// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { suggestConnectionKey } from './suggest-connection-key.helper';

describe('suggestConnectionKey', () => {
  it.each([
    ['Mail Reader', 'mailreader'],
    ['Zürich Büro 2', 'zurichburo2'],
    ['42 Tools', 'tools'],
    ['A very long connection name', 'averylongcon'],
    ['---', ''],
    ['', ''],
  ])('makes %j into %j', (name, key) => {
    expect(suggestConnectionKey(name)).toBe(key);
  });
});
