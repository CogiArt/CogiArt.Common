// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { KcHandOverService, KcHandOverTargetService } from '../../bar';
import { documentWithShell, fakeShell, FakeShell } from '../../testing/fake-shell.testing';
import { KcSectionJumpService } from './kc-section-jump.service';

const LISTEN = '/__shell/listen?contract=2';

describe('who tells the client shell that the page listens', () => {
  let shell: FakeShell;

  beforeEach(() => {
    vi.useFakeTimers();
    shell = fakeShell();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        { provide: DOCUMENT, useValue: documentWithShell(shell) },
      ],
    });
  });
  afterEach(() => vi.useRealTimers());

  it('is nobody while the shell services are only injected', () => {
    TestBed.inject(KcHandOverService);
    TestBed.inject(KcHandOverTargetService);
    TestBed.inject(KcSectionJumpService);
    vi.advanceTimersByTime(5000);

    expect(shell.navigations).toEqual([]);
    expect(shell.listeners()).toBe(0);
  });

  it('is the section jumps in a main window, which then handle open although the hand-over services are there', async () => {
    TestBed.inject(KcHandOverService);
    TestBed.inject(KcHandOverTargetService);
    TestBed.inject(KcSectionJumpService).start();
    TestBed.inject(KcHandOverTargetService).register({ check: () => null, commit: () => undefined });
    vi.advanceTimersByTime(5000);
    shell.post({ kc: 2, type: 'open', page: 'settings', section: 'write', top: 0 });
    await vi.advanceTimersByTimeAsync(100);

    expect(shell.navigations).toEqual([LISTEN]);
    expect(TestBed.inject(Router).url).toBe('/settings');
  });

  it('is the hand-over receiver in a bar window', () => {
    TestBed.inject(KcHandOverTargetService).register({ check: () => null, commit: () => undefined });
    vi.advanceTimersByTime(5000);

    expect(shell.navigations).toEqual([LISTEN]);
  });
});
