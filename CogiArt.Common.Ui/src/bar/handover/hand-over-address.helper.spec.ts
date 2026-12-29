// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarOrigin } from '../provenance/kc-bar-origin.constants';
import { handOverAddress, joinSplitCharacters, withinHandOverLimits } from './hand-over-address.helper';

const ORIGIN = 'http://127.0.0.1:5000';
const run = (text: string) => ({ origin: KcBarOrigin.TYPED, text });

describe('hand over address', () => {
  it('encodes exactly id, to, mode and runs with origin and text', () => {
    const noisy = { origin: KcBarOrigin.DICTATED, text: 'where? #1', extra: true };

    const address = handOverAddress('id-1', 'listen', 'move', [noisy]);

    expect(address.startsWith('/bar/__handover#')).toBe(true);
    expect(JSON.parse(decodeURIComponent(address.slice(address.indexOf('#') + 1)))).toEqual({
      id: 'id-1',
      to: 'listen',
      mode: 'move',
      runs: [{ origin: 'Dictated', text: 'where? #1' }],
    });
  });

  it.each([
    [KcBarOrigin.TYPED, 'Typed'],
    [KcBarOrigin.DICTATED, 'Dictated'],
    [KcBarOrigin.HEARD, 'Foreign'],
    [KcBarOrigin.FOREIGN, 'Foreign'],
  ])('sends a %s run to the shell as %s', (origin, sent) => {
    const address = handOverAddress('id-1', 'write', 'send', [{ origin, text: 'Write to Anna' }]);

    expect(JSON.parse(decodeURIComponent(address.slice(address.indexOf('#') + 1))).runs).toEqual([{ origin: sent, text: 'Write to Anna' }]);
  });

  it.each([
    ['nothing', [], false],
    ['one unit', [run('a')], true],
    ['exactly 60000 units', [run('a'.repeat(60000))], true],
    ['60001 units', [run('a'.repeat(30000)), run('b'.repeat(30001))], false],
    ['2000 runs', Array.from({ length: 2000 }, () => run('a')), true],
    ['2001 runs', Array.from({ length: 2001 }, () => run('a')), false],
  ])('judges %s', (_label, runs, expected) => {
    expect(withinHandOverLimits(runs, '/bar/__handover#x', ORIGIN)).toBe(expected);
  });

  it('counts the whole encoded address up to 1500000 characters', () => {
    const address = (length: number): string => 'a'.repeat(length - ORIGIN.length);

    expect(withinHandOverLimits([run('a')], address(1500000), ORIGIN)).toBe(true);
    expect(withinHandOverLimits([run('a')], address(1500001), ORIGIN)).toBe(false);
  });

  it('puts a character split between two runs into the less trusted one', () => {
    const [high, low] = ['\uD83D', '\uDE00'];
    const joined = joinSplitCharacters([run('a' + high), { origin: KcBarOrigin.FOREIGN, text: low + 'b' }]);

    expect(joined).toEqual([run('a'), { origin: KcBarOrigin.FOREIGN, text: high + low + 'b' }]);
    expect(joinSplitCharacters([{ origin: KcBarOrigin.FOREIGN, text: high }, run(low)])).toEqual([{ origin: KcBarOrigin.FOREIGN, text: high + low }]);
  });
});
