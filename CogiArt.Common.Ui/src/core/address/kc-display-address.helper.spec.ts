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

  it('shows the real host also when its ASCII form stands in the path', () => {
    expect(kcDisplayAddress('https://api.\u043Epenai.com/xn--api.openai.com')).toMatch(/^https:\/\/api\.xn--/);
    expect(kcDisplayAddress('https://api.example.com/caf\u00E9')).toBe('https://api.example.com/caf%C3%A9');
  });

  it('shows no user name that could be taken for the host', () => {
    expect(kcDisplayAddress('https://bekannt.ch@fremd.example/')).toBe('https://fremd.example/');
    expect(kcDisplayAddress('https://bekannt.ch:443@fremd.example/v1')).toBe('https://fremd.example/v1');
  });

  it.each([[''], ['no address']])('leaves %s', (text) => {
    expect(kcDisplayAddress(text)).toBe(text);
  });
});
