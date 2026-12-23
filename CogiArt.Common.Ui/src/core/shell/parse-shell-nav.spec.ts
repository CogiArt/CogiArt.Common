// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { kcShellNavItem } from './kc-shell-nav-item.helper';
import { kcShellNavAddress } from './kc-shell-nav-address.helper';
import { parseShellMessage } from './parse-shell-message.helper';

const item = { id: 'letters', label: 'Letters', icon: 'notes' };

describe('the navigation messages of the shell', () => {
  it('reads the pages of the front app and drops what is no page', () => {
    const data = { kc: 2, type: 'nav', role: 'write', page: 'settings', items: [item, { id: 'A b', label: 'x', icon: 'notes' }, { id: 'ok', label: ' ', icon: 'notes' }, 7] };

    expect(parseShellMessage(data)).toEqual({ type: 'nav', role: 'write', page: 'settings', items: [item] });
  });

  it('keeps the role of a front app it does not know, and drops one without a list or a page', () => {
    expect(parseShellMessage({ kc: 2, type: 'nav', role: 'dance', page: 'profile', items: [] })).toEqual({ type: 'nav', role: 'dance', page: 'profile', items: [] });
    expect(parseShellMessage({ kc: 2, type: 'nav', role: 'home', page: 'profile', items: [] })).toEqual({ type: 'nav', role: null, page: 'profile', items: [] });
    expect(parseShellMessage({ kc: 2, type: 'nav', role: 'write', page: 'other', items: [] })).toBeNull();
    expect(parseShellMessage({ kc: 2, type: 'nav', role: 'write', page: 'settings' })).toBeNull();
  });

  it('reads the id of a page to open', () => {
    expect(parseShellMessage({ kc: 2, type: 'nav-open', id: 'letters' })).toEqual({ type: 'nav-open', id: 'letters' });
    expect(parseShellMessage({ kc: 2, type: 'nav-open', id: '../x' })).toBeNull();
  });

  it('builds the report from the data only', () => {
    const address = kcShellNavAddress([{ ...item, path: '/secret' } as typeof item])!;

    expect(address.startsWith('/__shell/nav#')).toBe(true);
    expect(JSON.parse(decodeURIComponent(address.split('#')[1]))).toEqual({ items: [item] });
  });

  it.each([
    ['a bad id', [{ ...item, id: 'A' }]],
    ['a label of 81 characters', [{ ...item, label: 'a'.repeat(81) }]],
    ['a control character', [{ ...item, label: 'a\nb' }]],
    ['the same id twice', [item, item]],
    ['13 pages', Array.from({ length: 13 }, (_, at) => ({ ...item, id: `p${at}` }))],
  ])('sends nothing with %s', (_label, items) => {
    expect(kcShellNavAddress(items)).toBeNull();
  });
});

describe('settings sections in a report', () => {
  const section = (id: string) => ({ id, label: 'A', icon: 'a', group: 'settings' as const });
  const page = (id: string) => ({ id, label: 'A', icon: 'a' });
  const many = <T>(count: number, make: (id: string) => T, prefix: string): T[] => Array.from({ length: count }, (_, index) => make(`${prefix}${index}`));

  it('keeps the group and refuses any other one', () => {
    expect(kcShellNavItem(section('a'))).toEqual(section('a'));
    expect(kcShellNavItem({ ...page('a'), group: 'rail' })).toBeNull();
    expect(kcShellNavItem({ ...page('a'), group: null })).toBeNull();
  });

  it.each(['\u202a', '\u202e', '\u2066', '\u2069'])('refuses a label that turns the reading direction', (mark) => {
    expect(kcShellNavItem({ ...page('a'), label: `A${mark}B` })).toBeNull();
  });

  it('counts twelve per group, with ids unique across both', () => {
    expect(kcShellNavAddress([...many(12, page, 'p'), ...many(12, section, 's')])).not.toBeNull();
    expect(kcShellNavAddress(many(13, section, 's'))).toBeNull();
    expect(kcShellNavAddress(many(13, page, 'p'))).toBeNull();
    expect(kcShellNavAddress([page('a'), section('a')])).toBeNull();
  });
});
