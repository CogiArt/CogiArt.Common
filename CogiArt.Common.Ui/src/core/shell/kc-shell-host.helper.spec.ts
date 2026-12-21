// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { kcShellContract } from './kc-shell-host.helper';
import { KC_SHELL_MARKER } from './kc-shell.constants';

const withMarker = (marker: unknown): object => ({ [KC_SHELL_MARKER]: marker });

describe('kcShellContract', () => {
  it('returns the contract of a valid marker', () => {
    expect(kcShellContract(withMarker({ contract: 1 }))).toBe(1);
    expect(kcShellContract(withMarker({ contract: 7 }))).toBe(7);
  });

  it('accepts the frozen object the host injects', () => {
    expect(kcShellContract(withMarker(Object.freeze({ contract: 1 })))).toBe(1);
  });

  it.each([
    ['true', true],
    ['the string 1', '1'],
    ['zero', 0],
    ['a negative number', -1],
    ['a float', 1.5],
    ['NaN', Number.NaN],
    ['Infinity', Number.POSITIVE_INFINITY],
    ['null', null],
    ['undefined', undefined],
  ])('rejects a contract of %s', (_label, contract) => {
    expect(kcShellContract(withMarker({ contract }))).toBeNull();
  });

  it('rejects a marker object without a contract', () => {
    expect(kcShellContract(withMarker({}))).toBeNull();
  });

  it.each([
    ['true', true],
    ['a number', 1],
    ['a string', 'shell'],
    ['null', null],
    ['undefined', undefined],
  ])('rejects a marker global that is %s instead of an object', (_label, marker) => {
    expect(kcShellContract(withMarker(marker))).toBeNull();
  });

  it('returns null without a window or without the marker', () => {
    expect(kcShellContract(null)).toBeNull();
    expect(kcShellContract(undefined)).toBeNull();
    expect(kcShellContract({})).toBeNull();
  });

  it('reads only the property named by the marker constant', () => {
    expect(kcShellContract({ shell: { contract: 1 }, other: { contract: 1 } })).toBeNull();
  });

  it('returns null instead of throwing when reading the marker throws', () => {
    const view = Object.defineProperty({}, KC_SHELL_MARKER, {
      get: () => {
        throw new Error('blocked');
      },
    });

    expect(kcShellContract(view)).toBeNull();
  });

  it('returns null instead of throwing when reading the contract throws', () => {
    const marker = Object.defineProperty({}, 'contract', {
      get: () => {
        throw new Error('blocked');
      },
    });

    expect(kcShellContract(withMarker(marker))).toBeNull();
  });
});
