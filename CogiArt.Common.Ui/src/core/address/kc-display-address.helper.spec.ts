// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { kcDisplayAddress } from './kc-display-address.helper';

describe('kcDisplayAddress', () => {
  it('leaves an address with a plain host as it is', () => {
    expect(kcDisplayAddress('https://api.example.com/v1')).toBe('https://api.example.com/v1');
  });

  it('shows a letter of another script as what it is', () => {
    expect(kcDisplayAddress('https://api.\u043Epenai.com/v1')).toMatch(/^https:\/\/api\.xn--/);
  });

  it.each([[''], ['no address']])('leaves %s', (text) => {
    expect(kcDisplayAddress(text)).toBe(text);
  });
});
