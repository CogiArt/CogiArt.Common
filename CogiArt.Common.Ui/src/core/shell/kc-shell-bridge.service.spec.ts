// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { KC_SHELL_FRAME_PROPERTY, KC_SHELL_MARKER, KC_SHELL_ONE_BAR_PROPERTY } from './kc-shell.constants';
import { KcShellBridgeService } from './kc-shell-bridge.service';
import { KcUnsavedInputService } from '../unsaved-input/kc-unsaved-input.service';

const LISTEN = '/__shell/listen?contract=2';
const roles = { kc: 2, type: 'roles', self: 'write', roles: [{ role: 'listen', name: 'Alpha', state: 'answers', handover: true }] };

describe('KcShellBridgeService', () => {
  const create = (shell: FakeShell): KcShellBridgeService => {
    TestBed.configureTestingModule({ providers: [{ provide: DOCUMENT, useValue: { defaultView: shell.view } }] });
    return TestBed.inject(KcShellBridgeService);
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('registers the listener first and then says once that it listens', () => {
    const shell = fakeShell();
    const bridge = create(shell);

    bridge.start();
    bridge.start();

    expect(shell.listeners()).toBe(1);
    expect(shell.navigations).toEqual([]);
    vi.advanceTimersByTime(2000);
    expect(shell.navigations).toEqual([LISTEN]);
    expect(shell.events).toEqual(['listen', 'navigate']);
    expect(bridge.listening()).toBe(true);
  });

  it('loads its reserved addresses without the question about unsaved input', () => {
    const shell = fakeShell();
    const bridge = create(shell);
    TestBed.inject(KcUnsavedInputService).register({ input: () => true });
    bridge.start();
    vi.advanceTimersByTime(2000);
    TestBed.tick();
    expect(shell.unload()).toBe(true);

    bridge.requestRoles();

    expect(shell.navigations).toContain('/__shell/roles');
    expect(shell.asked).toEqual([]);
  });

  it('waits a moment before saying so, so a ready signal of the same task is not replaced', () => {
    const shell = fakeShell();
    create(shell).start();

    vi.advanceTimersByTime(100);

    expect(shell.navigations).toEqual([]);
  });

  it.each([
    ['contract 1', fakeShell(1)],
    ['a plain browser', fakeShell(null, false)],
    ['no webview', fakeShell(2, false)],
  ])('sends and registers nothing with %s', (_label, shell) => {
    const bridge = create(shell);

    bridge.start();
    bridge.requestRoles();
    bridge.navigate('/bar/__handover');
    vi.advanceTimersByTime(5000);

    expect(shell.listeners()).toBe(0);
    expect(shell.navigations).toEqual([]);
    expect(bridge.listening()).toBe(false);
  });

  it('exposes the roles and asks for them again', () => {
    const shell = fakeShell();
    const bridge = create(shell);
    bridge.start();
    vi.advanceTimersByTime(2000);
    expect(bridge.roles()).toBeNull();

    shell.post(roles);
    bridge.requestRoles();

    expect(bridge.self()).toBe('write');
    expect(bridge.roles()).toEqual([{ role: 'listen', name: 'Alpha', state: 'answers', handover: true }]);
    expect(shell.navigations.at(-1)).toBe('/__shell/roles');
  });

  it('takes its own role in the one bar from the front only, never from a role list', () => {
    const shell = fakeShell();
    shell.view[KC_SHELL_MARKER] = { contract: 2, [KC_SHELL_FRAME_PROPERTY]: true, [KC_SHELL_ONE_BAR_PROPERTY]: true };
    const bridge = create(shell);
    bridge.start();

    shell.post({ kc: 2, type: 'front', role: 'listen' });
    shell.post({ ...roles, self: 'home' });

    expect(bridge.self()).toBe('listen');
    expect(bridge.roles()).toHaveLength(1);
    shell.post(roles);
    expect(bridge.self()).toBe('listen');
  });

  it('hands messages to subscribers until they leave, and ignores unknown ones', () => {
    const shell = fakeShell();
    const bridge = create(shell);
    const seen: string[] = [];
    const leave = bridge.onMessage((message) => seen.push(message.type));
    bridge.start();

    shell.post({ kc: 2, type: 'folded' });
    shell.post({ kc: 2, type: 'appearance' });
    leave();
    shell.post({ kc: 2, type: 'folded' });

    expect(seen).toEqual(['folded']);
  });
});
