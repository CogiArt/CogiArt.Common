// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { parseShellMessage } from './parse-shell-message.helper';

const runs = [{ origin: 'Typed', text: 'a ' }, { origin: 'Dictated', text: 'b' }];
const handover = { kc: 2, type: 'handover', id: 'id-1', from: 'listen', mode: 'send', provenOnThisPc: true, runs };

describe('parseShellMessage', () => {
  it.each([
    ['nothing', undefined],
    ['null', null],
    ['a string', 'folded'],
    ['another protocol', { kc: 1, type: 'folded' }],
    ['no protocol', { type: 'folded' }],
    ['an unknown type', { kc: 2, type: 'appearance' }],
    ['no type', { kc: 2 }],
  ])('ignores %s', (_label, data) => {
    expect(parseShellMessage(data)).toBeNull();
  });

  it('reads a failed switch with and without a reason', () => {
    expect(parseShellMessage({ kc: 2, type: 'switch-result', to: 'listen', status: 'failed', reason: 'unavailable' })).toEqual({ type: 'switch-result', to: 'listen', status: 'failed', reason: 'unavailable' });
    expect(parseShellMessage({ kc: 2, type: 'switch-result', to: 'listen', status: 'failed' })).toEqual({ type: 'switch-result', to: 'listen', status: 'failed', reason: null });
  });

  it('reads an invalid switch whose target Ianus left empty', () => {
    expect(parseShellMessage({ kc: 2, type: 'switch-result', to: '', status: 'failed', reason: 'invalid' })).toEqual({ type: 'switch-result', to: null, status: 'failed', reason: 'invalid' });
  });

  it.each([
    ['an unknown role', { to: 'dance', status: 'failed' }],
    ['another status', { to: 'listen', status: 'taken' }],
  ])('ignores a switch result with %s', (_label, fields) => {
    expect(parseShellMessage({ kc: 2, type: 'switch-result', ...fields })).toBeNull();
  });

  it('reads folded and ignores unknown fields', () => {
    expect(parseShellMessage({ kc: 2, type: 'folded', extra: 1 })).toEqual({ type: 'folded' });
  });

  it('reads roles and drops entries it does not know', () => {
    const data = {
      kc: 2,
      type: 'roles',
      self: 'write',
      roles: [
        { role: 'listen', name: 'Alpha', state: 'answers', handover: true, extra: 1 },
        { role: 'dance', name: 'Beta', state: 'answers', handover: true },
        { role: 'conduct', name: 'Gamma', state: 'asleep', handover: true },
      ],
    };

    expect(parseShellMessage(data)).toEqual({ type: 'roles', self: 'write', roles: [{ role: 'listen', name: 'Alpha', state: 'answers', handover: true }] });
  });

  it('reads a handover with the runs as they are', () => {
    const { kc: _kc, ...expected } = handover;

    expect(parseShellMessage({ ...handover, later: 'x' })).toEqual(expected);
  });

  it('never lets an unknown origin count as the owner words', () => {
    const message = parseShellMessage({ ...handover, runs: [{ origin: 'Spoken', text: 'x' }] });

    expect(message).toMatchObject({ runs: [{ origin: 'Foreign', text: 'x' }] });
  });

  it('counts anything but true as not proven', () => {
    expect(parseShellMessage({ ...handover, provenOnThisPc: 'true' })).toMatchObject({ provenOnThisPc: false });
  });

  it.each([
    ['no id', { id: '' }],
    ['an unknown sender', { from: 'dance' }],
    ['an unknown mode', { mode: 'copy' }],
    ['runs that are no list', { runs: 'a' }],
    ['a run without text', { runs: [{ origin: 'Typed' }] }],
  ])('ignores a handover with %s', (_label, change) => {
    expect(parseShellMessage({ ...handover, ...change })).toBeNull();
  });

  it('reads commit, result, open and open-result', () => {
    expect(parseShellMessage({ kc: 2, type: 'handover-commit', id: 'a' })).toEqual({ type: 'handover-commit', id: 'a' });
    expect(parseShellMessage({ kc: 2, type: 'handover-result', id: 'a', status: 'taken' })).toEqual({ type: 'handover-result', id: 'a', status: 'taken', reason: null });
    expect(parseShellMessage({ kc: 2, type: 'handover-result', id: 'a', status: 'refused', reason: 'busy' })).toEqual({ type: 'handover-result', id: 'a', status: 'refused', reason: 'busy' });
    expect(parseShellMessage({ kc: 2, type: 'handover-result', id: 'a', status: 'maybe' })).toBeNull();
    expect(parseShellMessage({ kc: 2, type: 'open', page: 'settings', section: 'write', top: 240 })).toEqual({ type: 'open', page: 'settings', section: 'write', top: 240 });
    expect(parseShellMessage({ kc: 2, type: 'open-result', role: 'write', status: 'failed', reason: 'unavailable' })).toEqual({ type: 'open-result', role: 'write', status: 'failed', reason: 'unavailable' });
  });
});
