// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isPlainHttpToAnotherMachine } from './mcp-public-address.helper';

describe('isPlainHttpToAnotherMachine', () => {
  it.each(['http://app.example.org', 'http://192.168.1.20:5180', 'HTTP://App.Example.org/', 'http://10.0.0.5'])('warns for %s', (url) => {
    expect(isPlainHttpToAnotherMachine(url)).toBe(true);
  });

  it.each([
    'https://app.example.org',
    'http://localhost:4300',
    'http://LOCALHOST',
    'http://demo.localhost:4300',
    'http://127.0.0.1:5180',
    'http://127.12.0.3',
    'http://[::1]:5180',
    'not a url',
    '',
  ])('does not warn for %s', (url) => {
    expect(isPlainHttpToAnotherMachine(url)).toBe(false);
  });
});
