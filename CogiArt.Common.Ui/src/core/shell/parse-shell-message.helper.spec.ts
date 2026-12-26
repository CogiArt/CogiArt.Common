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

  it('reads what a frame is asked to open, apart from the jump of a text window', () => {
    const item = '0f8fad5b-d9cb-469f-a165-70867728950e';
    for (const page of ['start', 'settings', 'profile']) {
      expect(parseShellMessage({ kc: 2, type: 'open', role: 'write', page })).toEqual({ type: 'frame-open', role: 'write', page });
    }
    expect(parseShellMessage({ kc: 2, type: 'open', role: 'research', page: 'item', item, top: 3 })).toEqual({ type: 'frame-open', role: 'research', page: 'item', item });
  });

  it.each([
    ['an unknown role', { role: 'dance', page: 'settings' }],
    ['the house as a role', { role: 'home', page: 'settings' }],
    ['no page', { role: 'write' }],
    ['an unknown page', { role: 'write', page: 'somewhere' }],
    ['an item without an identifier', { role: 'write', page: 'item' }],
    ['an item that is no GUID', { role: 'write', page: 'item', item: '../settings' }],
  ])('ignores an open for a frame with %s, also when it looks like the older form', (_label, fields) => {
    expect(parseShellMessage({ kc: 2, type: 'open', section: 'write', top: 0, ...fields })).toBeNull();
  });

  it('reads a failed switch with and without a reason', () => {
    expect(parseShellMessage({ kc: 2, type: 'switch-result', to: 'listen', status: 'failed', reason: 'unavailable' })).toEqual({ type: 'switch-result', to: 'listen', status: 'failed', reason: 'unavailable' });
    expect(parseShellMessage({ kc: 2, type: 'switch-result', to: 'listen', status: 'failed' })).toEqual({ type: 'switch-result', to: 'listen', status: 'failed', reason: null });
  });

  it('reads an invalid switch whose target Ianus left empty', () => {
    expect(parseShellMessage({ kc: 2, type: 'switch-result', to: '', status: 'failed', reason: 'invalid' })).toEqual({ type: 'switch-result', to: null, status: 'failed', reason: 'invalid' });
  });

  it.each([
    ['another status', { to: 'listen', status: 'taken' }],
  ])('ignores a switch result with %s', (_label, fields) => {
    expect(parseShellMessage({ kc: 2, type: 'switch-result', ...fields })).toBeNull();
  });

  it('keeps a failed switch whose target it does not know, without a target', () => {
    expect(parseShellMessage({ kc: 2, type: 'switch-result', to: 'dance', status: 'failed' })).toEqual({ type: 'switch-result', to: null, status: 'failed', reason: null });
  });

  it('knows the research role, and the house only as the page own place', () => {
    const entry = (role: string) => ({ role, name: role, state: 'answers', handover: false });
    const data = { kc: 2, type: 'roles', self: 'research', roles: [entry('research'), entry('home'), entry('dance')] };

    expect(parseShellMessage(data)).toMatchObject({ self: 'research', roles: [{ role: 'research' }, { role: 'dance' }] });
    expect(parseShellMessage({ ...data, self: 'home' })).toMatchObject({ self: 'home' });
  });

  it.each([['dance'], [undefined], [7]])('keeps the list of apps when its own role is %s, with no own role', (self) => {
    const data = { kc: 2, type: 'roles', self, roles: [{ role: 'listen', name: 'Alpha', state: 'answers', handover: true }] };

    expect(parseShellMessage(data)).toMatchObject({ type: 'roles', self: null, roles: [{ role: 'listen' }] });
  });

  it.each([['dance'], ['home']])('keeps a handover and a sign-in request from %s, with no sender', (from) => {
    expect(parseShellMessage({ ...handover, from })).toMatchObject({ type: 'handover', id: 'id-1', from: null });
    expect(parseShellMessage({ kc: 2, type: 'sign-in-request', ref: '1', from, mode: 'silent', request: 'abc' })).toMatchObject({ type: 'sign-in-request', from: null, request: 'abc' });
  });

  it('keeps an open and its result when it does not know the role', () => {
    expect(parseShellMessage({ kc: 2, type: 'open', page: 'settings', section: 'dance', top: 4 })).toEqual({ type: 'open', page: 'settings', section: null, top: 4 });
    expect(parseShellMessage({ kc: 2, type: 'open-result', role: 'dance', status: 'failed' })).toEqual({ type: 'open-result', role: null, status: 'failed', reason: null });
  });

  it('reads folded and ignores unknown fields', () => {
    expect(parseShellMessage({ kc: 2, type: 'folded', extra: 1 })).toEqual({ type: 'folded' });
  });

  it('reads roles, keeps an app it does not know by its name and drops broken entries', () => {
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

    expect(parseShellMessage(data)).toEqual({
      type: 'roles',
      self: 'write',
      roles: [
        { role: 'listen', name: 'Alpha', state: 'answers', handover: true },
        { role: 'dance', name: 'Beta', state: 'answers', handover: true },
      ],
    });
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

describe('parseShellMessage and apps the library does not know', () => {
  it('keeps the entry, so its reported name can be shown', () => {
    const entry = { role: 'dance', name: 'Beta', state: 'answers', handover: true };

    expect(parseShellMessage({ kc: 2, type: 'roles', self: 'write', roles: [entry, { ...entry, role: '' }] })).toMatchObject({ roles: [entry] });
  });

  it('reads the request for the microphone only with a state and a positive whole time', () => {
    for (const on of [true, false]) {
      expect(parseShellMessage({ kc: 2, type: 'microphone', on, withinMs: 4200 })).toEqual({ type: 'microphone', on, withinMs: 4200 });
    }
    expect(parseShellMessage({ kc: 2, type: 'microphone', withinMs: 4200 })).toBeNull();
    for (const withinMs of [undefined, 0, -1, 1.5, '4200']) {
      expect(parseShellMessage({ kc: 2, type: 'microphone', on: true, withinMs })).toBeNull();
    }
  });
});
