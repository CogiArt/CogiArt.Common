// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { appLinkCodeHost } from './app-link-code-host.helper';

const encoded = (text: string): string => btoa(text).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');

describe('appLinkCodeHost', () => {
  it('names the host the link code leads to', () => {
    expect(appLinkCodeHost(` cogiart-link1.${encoded('https://home.example.com:8443')}.c2VjcmV0 `)).toBe('home.example.com:8443');
  });

  it.each(['', 'cogiart-link1', 'other.aHR0cHM6Ly9hLmV4YW1wbGU.x', `cogiart-link1.${encoded('no address')}.x`, 'cogiart-link1.%%%.x'])(
    'names nothing for %s',
    (code) => {
      expect(appLinkCodeHost(code)).toBe('');
    },
  );
});
