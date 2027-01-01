// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Observable, of, Subject, throwError } from 'rxjs';
import { KcSessionEndService, KcUnsavedInputService } from '../../core';
import { KC_SIGN_OUT_WAIT_MS } from './kc-shell-sign-out.constants';
import { KcShellSignOutService } from './kc-shell-sign-out.service';
import { configureLinkedSignIn, LinkedSignInContext, post, signInAddresses, tickShell } from './linked-sign-in.testing';

const NAME = 'test-windows';
const LEAVING = 'leaving';
const ENDED = 'signed-out';

class FakeChannel {
  static opened: FakeChannel[] = [];
  readonly sent: unknown[] = [];
  onmessage: ((event: { data: unknown }) => void) | null = null;
  constructor(readonly name: string) {
    FakeChannel.opened.push(this);
  }
  postMessage(data: unknown): void {
    this.sent.push(data);
  }
  close(): void {
    this.onmessage = null;
  }
}

describe('a sign-out in another window of the app', () => {
  let context: LinkedSignInContext;
  let service: KcShellSignOutService;
  let session: () => Observable<unknown>;
  let ended: number;
  let shown: number;
  let heard: (boolean | undefined)[];
  let left: number;

  const create = async (windows: string | undefined = NAME): Promise<void> => {
    context = configureLinkedSignIn();
    service = TestBed.inject(KcShellSignOutService);
    session = () => of(undefined);
    ended = shown = left = 0;
    heard = [];
    TestBed.inject(KcSessionEndService).leaving.subscribe(() => left++);
    service.start({
      windows,
      endSession: () => {
        ended++;
        return session();
      },
      showSignedOut: (elsewhere?: boolean) => {
        shown++;
        heard.push(elsewhere);
      },
    });
    await tickShell();
  };
  const sent = (): unknown[] => FakeChannel.opened[0].sent;
  const hears = async (data: unknown): Promise<void> => {
    FakeChannel.opened[0].onmessage?.({ data });
    await tickShell();
  };
  const holdText = (): (() => void) => TestBed.inject(KcUnsavedInputService).register({ input: () => true });

  beforeEach(() => {
    vi.useFakeTimers();
    FakeChannel.opened = [];
    vi.stubGlobal('BroadcastChannel', FakeChannel);
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
    TestBed.resetTestingModule();
  });

  it('is told with the click, and of the end only once the server has confirmed it', async () => {
    await create();
    const logout = new Subject<void>();
    session = () => logout;
    const done = service.signOut();
    expect(FakeChannel.opened[0].name).toBe(NAME);
    expect(sent()).toEqual([LEAVING]);

    logout.complete();
    await done;
    expect(sent()).toEqual([LEAVING, ENDED]);
  });

  it.each<[string, () => Observable<unknown>]>([
    ['stays silent', () => new Subject<void>()],
    ['refuses', () => throwError(() => new HttpErrorResponse({ status: 500 }))],
  ])('is not told of an end when the server %s', async (_how, end) => {
    await create();
    session = end;
    void service.signOut();
    await vi.advanceTimersByTimeAsync(KC_SIGN_OUT_WAIT_MS);

    expect(sent()).toEqual([LEAVING]);
  });

  it('is told of a sign-out by the client too', async () => {
    await create();
    await post(context.shell, { type: 'signed-out', ref: '12' });

    expect(sent()).toEqual([LEAVING, ENDED]);
  });

  it('only lets secret values go at the first word, and passes nothing on', async () => {
    await create();
    holdText();
    await hears(LEAVING);

    expect([left, ended, shown, service.holding()]).toEqual([1, 0, 0, false]);
    expect(sent()).toEqual([]);
    expect(signInAddresses(context.shell)).toEqual([]);
  });

  it('shows the app as signed out at the second, without ending, reporting or passing on anything', async () => {
    await create();
    await hears(ENDED);

    expect([left, ended, shown]).toEqual([1, 0, 1]);
    expect(sent()).toEqual([]);
    expect(signInAddresses(context.shell)).toEqual([]);
  });

  it('tells the app whether the session was ended here or only heard of', async () => {
    await create();
    await hears(ENDED);
    await service.signOut();
    await tickShell();

    expect(heard).toEqual([true, false]);
  });

  it('still tells it after the person has answered the notice', async () => {
    await create();
    const release = holdText();
    await hears(ENDED);
    release();
    service.release();
    await tickShell();

    expect(heard).toEqual([true]);
  });

  it('keeps other unsaved text at the second word and says so', async () => {
    await create();
    holdText();
    await hears(ENDED);
    expect([service.holding(), service.keptSignedOut(), shown]).toEqual([true, true, 0]);

    service.release();
    await tickShell();
    expect([service.keptSignedOut(), shown]).toEqual([false, 1]);
  });

  it('leaves the page to the own sign-out that is still on its way', async () => {
    await create();
    const logout = new Subject<void>();
    session = () => logout;
    const done = service.signOut();
    await hears(ENDED);
    expect(shown).toBe(0);

    logout.complete();
    await done;
    await tickShell();
    expect(shown).toBe(1);
  });

  it('does nothing at any other message', async () => {
    await create();
    for (const data of ['', 'x', null, { type: ENDED }]) await hears(data);

    expect([left, ended, shown]).toEqual([0, 0, 0]);
  });

  it('is no matter for an app that names no channel, nor for a browser without one', async () => {
    await create('');
    await service.signOut();
    expect(FakeChannel.opened).toEqual([]);

    TestBed.resetTestingModule();
    vi.stubGlobal('BroadcastChannel', undefined);
    await create();
    expect(await service.signOut()).toBe(true);
  });
});
