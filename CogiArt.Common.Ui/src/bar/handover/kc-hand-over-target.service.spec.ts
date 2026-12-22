// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { KcHandOver } from './kc-hand-over.interface';
import { KcHandOverRefusal } from './kc-hand-over-refusal.type';
import { KcHandOverTargetService } from './kc-hand-over-target.service';

const runs = [{ origin: 'Typed', text: 'Where is ' }, { origin: 'Foreign', text: 'it' }];
const handover = (id: string, mode = 'send') => ({ kc: 2, type: 'handover', id, from: 'write', mode, provenOnThisPc: true, runs });
const commit = (id: string) => ({ kc: 2, type: 'handover-commit', id });

describe('KcHandOverTargetService', () => {
  let shell: FakeShell;
  let service: KcHandOverTargetService;
  let refusal: KcHandOverRefusal | null;
  let applied: KcHandOver[];
  let leave: () => void;

  const results = (): string[] => shell.navigations.filter((url) => url.startsWith('/bar/__handover-result'));

  const setup = (fake: FakeShell = fakeShell()): void => {
    shell = fake;
    TestBed.configureTestingModule({ providers: [{ provide: DOCUMENT, useValue: { defaultView: shell.view } }] });
    service = TestBed.inject(KcHandOverTargetService);
    leave = service.register({ check: () => refusal, commit: (received) => applied.push(received) });
    vi.advanceTimersByTime(300);
  };

  beforeEach(() => {
    vi.useFakeTimers();
    refusal = null;
    applied = [];
  });
  afterEach(() => vi.useRealTimers());

  it('starts listening when the app registers', () => {
    setup();

    expect(shell.navigations).toEqual(['/__shell/listen?contract=2']);
  });

  it('registers nothing in a plain browser', () => {
    setup(fakeShell(null, false));

    expect(shell.listeners()).toBe(0);
    expect(shell.navigations).toEqual([]);
  });

  it('answers taken at once, changes nothing and applies only on the commit of the same id', () => {
    setup();

    shell.post(handover('a'));

    expect(results()).toEqual(['/bar/__handover-result?id=a&status=taken']);
    expect(applied).toEqual([]);

    shell.post(commit('b'));
    expect(applied).toEqual([]);
    shell.post(commit('a'));
    shell.post(commit('a'));

    expect(applied).toEqual([{ id: 'a', from: 'write', mode: 'send', runs, text: 'Where is it', provenOnThisPc: true }]);
  });

  it.each(['signed-out', 'not-ready', 'too-long', 'busy'] as const)('refuses with %s and never applies', (reason) => {
    setup();
    refusal = reason;

    shell.post(handover('a'));
    shell.post(commit('a'));

    expect(results()).toEqual(['/bar/__handover-result?id=a&status=refused&reason=' + reason]);
    expect(applied).toEqual([]);
  });

  it('refuses as not ready when the check fails', () => {
    setup();
    leave();
    service.register({
      check: () => {
        throw new Error('broken');
      },
      commit: (received) => applied.push(received),
    });

    shell.post(handover('a'));

    expect(results()).toEqual(['/bar/__handover-result?id=a&status=refused&reason=not-ready']);
  });

  it('discards the text without a commit within five seconds', () => {
    setup();
    shell.post(handover('a'));

    vi.advanceTimersByTime(5001);
    shell.post(commit('a'));

    expect(applied).toEqual([]);
  });

  it('refuses as not ready once the app left', () => {
    setup();
    shell.post(handover('a'));
    leave();
    shell.post(commit('a'));
    shell.post(handover('b'));

    expect(applied).toEqual([]);
    expect(results().at(-1)).toBe('/bar/__handover-result?id=b&status=refused&reason=not-ready');
  });
});
