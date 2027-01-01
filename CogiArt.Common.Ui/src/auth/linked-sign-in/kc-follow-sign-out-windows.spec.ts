// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { effect } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NEVER, Observable, of, Subject, throwError } from 'rxjs';
import { KcSessionEndService } from '../../core';
import { DataAuthService } from '../shared/data-auth.service';
import { SessionState } from '../shared/session-state.interface';
import { SessionStateService } from '../shared/session-state.service';
import { kcBarSignIn } from './kc-bar-sign-in.helper';
import { KcBarSignIn } from './kc-bar-sign-in.interface';
import { kcFollowSignOutWindows } from './kc-follow-sign-out-windows.helper';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KC_SIGN_OUT_WAIT_MS } from './kc-shell-sign-out.constants';
import { KcShellSignOutService } from './kc-shell-sign-out.service';
import { configureLinkedSignIn, LinkedSignInContext, post, signInAddresses, START_URL, tickShell } from './linked-sign-in.testing';

const LEAVING = 'leaving';
const ENDED = 'signed-out';
const SIGNED_IN = 'signed-in';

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

const state = (name: string): SessionState => ({ state: name }) as SessionState;
const failure = (status: number): Observable<never> => throwError(() => new HttpErrorResponse({ status }));

describe('the sign-out button of a page and the other windows of the app', () => {
  let context: LinkedSignInContext;
  let session: SessionStateService;
  let logout: () => Observable<void>;
  let read: () => Observable<SessionState>;
  let logouts: number;
  let reads: number;
  let left: number;
  let ends: number;

  const create = async (follows = true): Promise<void> => {
    logout = () => of(undefined);
    read = () => of(state('SignedIn'));
    logouts = reads = left = ends = 0;
    const api = {
      signOut: () => {
        logouts++;
        return logout();
      },
      state: () => {
        reads++;
        return read();
      },
    };
    context = configureLinkedSignIn({}, [{ provide: DataAuthService, useValue: api }]);
    session = TestBed.inject(SessionStateService);
    session.load().subscribe();
    TestBed.inject(KcSessionEndService).leaving.subscribe(() => left++);
    TestBed.inject(KcSessionEndService).ended.subscribe(() => ends++);
    if (follows) TestBed.runInInjectionContext(() => kcFollowSignOutWindows());
    await tickShell();
    reads = 0;
  };
  const channel = (): FakeChannel => FakeChannel.opened[0];
  const hears = async (data: unknown): Promise<void> => {
    channel().onmessage?.({ data });
    TestBed.tick();
    await tickShell();
  };
  const name = (): string | undefined => session.state()?.state;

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

  describe('the window with the button', () => {
    it('says with the click that the person leaves and nothing more while the server is silent', async () => {
      await create();
      logout = () => NEVER;
      session.signOut().subscribe();
      expect(channel().sent).toEqual([LEAVING]);

      await vi.advanceTimersByTimeAsync(2 * KC_SIGN_OUT_WAIT_MS);
      expect(channel().sent).toEqual([LEAVING]);
    });

    it.each([500, 503, 0])('claims no end when the sign-out failed with %s', async (status) => {
      await create();
      logout = () => failure(status);
      session.signOut().subscribe();

      expect(channel().sent).toEqual([LEAVING]);
    });

    it.each([
      ['the server confirmed it', () => of(undefined)],
      ['there was no session any more', () => failure(401)],
    ])('says the end as soon as %s, without waiting for the state', async (_name, end) => {
      await create();
      logout = end;
      read = () => NEVER;
      session.signOut().subscribe();

      expect(channel().sent).toEqual([LEAVING, ENDED]);
    });

    it('says an end that is confirmed after the wait too', async () => {
      await create();
      const late = new Subject<void>();
      logout = () => late;
      session.signOut().subscribe();
      await vi.advanceTimersByTimeAsync(2 * KC_SIGN_OUT_WAIT_MS);
      late.complete();

      expect(channel().sent).toEqual([LEAVING, ENDED]);
    });
  });

  describe('another window', () => {
    it('only lets secret values go at the first word', async () => {
      await create();
      await hears(LEAVING);

      expect([left, ends, reads, logouts, name()]).toEqual([1, 0, 0, 0, 'SignedIn']);
      expect(channel().sent).toEqual([]);
    });

    it('lets secret values go at once at the second, asks the server and answers nobody', async () => {
      await create();
      const answer = new Subject<SessionState>();
      read = () => answer;
      await hears(ENDED);
      expect([name(), left, ends, reads, logouts]).toEqual(['SignedIn', 1, 0, 1, 0]);

      answer.next(state('SignedOut'));
      expect([name(), left, ends, reads, logouts]).toEqual(['SignedOut', 1, 1, 1, 0]);
      expect(channel().sent).toEqual([]);
    });

    it('believes the word when the state cannot be read', async () => {
      await create();
      read = () => failure(503);
      await hears(ENDED);

      expect([name(), ends]).toEqual(['SignedOut', 1]);
    });

    it('believes the word when the server does not answer in time', async () => {
      await create();
      read = () => NEVER;
      channel().onmessage?.({ data: ENDED });
      await vi.advanceTimersByTimeAsync(KC_SIGN_OUT_WAIT_MS - 1);
      expect(name()).toBe('SignedIn');
      await vi.advanceTimersByTimeAsync(1);

      expect([name(), ends]).toEqual(['SignedOut', 1]);
    });

    it('keeps everything but the secret values when the word is older than a new sign-in', async () => {
      await create();
      const names: (string | undefined)[] = [];
      TestBed.runInInjectionContext(() => effect(() => void names.push(name())));
      await hears(ENDED);

      expect([new Set(names), left, ends]).toEqual([new Set(['SignedIn']), 1, 0]);
      void TestBed.inject(KcLinkedSignInService).afterUnauthorized();
      await tickShell();
      context.http.expectOne(START_URL);
    });

    it('keeps a sign-in it learned of while its own question got no answer', async () => {
      await create();
      read = () => NEVER;
      channel().onmessage?.({ data: ENDED });
      read = () => of(state('SignedIn'));
      session.load().subscribe();
      await vi.advanceTimersByTimeAsync(KC_SIGN_OUT_WAIT_MS);

      expect([name(), ends]).toEqual(['SignedIn', 0]);
    });

    it.each([
      ['the server confirmed the end', () => of(state('SignedOut'))],
      ['the state could not be read', () => failure(503)],
    ])('may ask silently again once the person has signed in with the own password after %s', async (_name, answer) => {
      await create();
      read = answer;
      await hears(ENDED);
      const linked = TestBed.inject(KcLinkedSignInService);
      void linked.afterUnauthorized();
      await tickShell();
      context.http.expectNone(START_URL);

      read = () => of(state('SignedIn'));
      session.load().subscribe();
      void linked.afterUnauthorized();
      await tickShell();
      context.http.expectOne(START_URL);
    });

    it('keeps no memory of a word that was older than a new sign-in', async () => {
      await create();
      await hears(ENDED);
      read = () => of(state('SignedOut'));
      session.load().subscribe();
      read = () => of(state('SignedIn'));
      const signedIn = vi.spyOn(TestBed.inject(KcLinkedSignInService), 'signedIn');
      session.load().subscribe();

      expect(signedIn).not.toHaveBeenCalled();
    });

    it('asks the client for no silent sign-in while it reads', async () => {
      await create();
      read = () => NEVER;
      channel().onmessage?.({ data: ENDED });
      const linked = TestBed.inject(KcLinkedSignInService);
      void linked.open();
      void linked.afterUnauthorized();
      void linked.retryQuietly();
      await tickShell();

      context.http.expectNone(START_URL);
      expect(signInAddresses(context.shell)).toEqual([]);
    });

    it('asks the client for no silent sign-in on the page that follows', async () => {
      await create();
      read = () => of(state('SignedOut'));
      await hears(ENDED);
      void TestBed.inject(KcLinkedSignInService).open();
      await tickShell();

      context.http.expectNone(START_URL);
      expect(signInAddresses(context.shell)).toEqual([]);
    });

    it('with a bar handles the end once, in the way of the bar', async () => {
      await create();
      let shown = 0;
      TestBed.runInInjectionContext(() =>
        kcBarSignIn({
          signedOut: () => name() === 'SignedOut',
          ownSignIn: () => undefined,
          signOut: {
            endSession: () => TestBed.inject(DataAuthService).signOut(),
            showSignedOut: () => {
              shown++;
              session.markSignedOut();
              session.load().subscribe();
            },
          },
        }),
      );
      await tickShell();
      read = () => of(state('SignedOut'));
      await hears(ENDED);

      expect([shown, reads, logouts, name()]).toEqual([1, 1, 0, 'SignedOut']);
      expect(channel().sent).toEqual([]);
      context.http.expectNone(START_URL);
      expect(signInAddresses(context.shell)).toEqual([]);
    });
  });

  describe('the silent sign-in of a bar after another window ended the session', () => {
    const bar = async (): Promise<KcBarSignIn> => {
      await create();
      const signIn = TestBed.runInInjectionContext(() =>
        kcBarSignIn({
          signedOut: () => name() === 'SignedOut',
          ownSignIn: () => undefined,
          signOut: {
            endSession: () => TestBed.inject(DataAuthService).signOut(),
            showSignedOut: () => {
              session.markSignedOut();
              session.load().subscribe();
            },
          },
        }),
      );
      await tickShell();
      read = () => of(state('SignedOut'));
      return signIn;
    };
    const asks = async (ask: () => unknown): Promise<number> => {
      void ask();
      await tickShell();
      return context.http.match(START_URL).length;
    };

    it('does not start when the person goes to the bar', async () => {
      const signIn = await bar();
      await hears(ENDED);

      expect(await asks(() => signIn.retry())).toBe(0);
      expect(signInAddresses(context.shell)).toEqual([]);
    });

    it('starts again once the client has told everyone of the sign-out', async () => {
      const signIn = await bar();
      await hears(ENDED);
      await post(context.shell, { type: 'signed-out', ref: '3' });

      expect(await asks(() => signIn.retry())).toBe(1);
    });

    it('starts again when the person signs in by the button of the bar', async () => {
      const signIn = await bar();
      await hears(ENDED);

      expect(await asks(() => signIn.signIn())).toBe(1);
    });

    it.each([
      ['another window told of', () => hears(ENDED)],
      ['the client told of', () => post(context.shell, { type: 'signed-out', ref: '4' })],
    ])('renews an expired session again after an end %s and a sign-in on the page', async (_name, end) => {
      await bar();
      await end();
      read = () => of(state('SignedIn'));
      session.load().subscribe();

      expect(await asks(() => TestBed.inject(KcLinkedSignInService).afterUnauthorized())).toBe(1);
    });
  });

  describe('a sign-in', () => {
    const signedOutWindow = async (): Promise<void> => {
      await create();
      read = () => of(state('SignedOut'));
      session.load().subscribe();
      left = ends = reads = 0;
    };

    it('is told to the other windows once, by the window that was signed out', async () => {
      await signedOutWindow();
      read = () => of(state('SignedIn'));
      session.load().subscribe();
      session.load().subscribe();

      expect(channel().sent).toEqual([SIGNED_IN]);
    });

    it('is not told by a window that finds itself signed in', async () => {
      await create();
      session.load().subscribe();

      expect(channel().sent).toEqual([]);
    });

    it('heard of makes a signed-out window read the state', async () => {
      await signedOutWindow();
      read = () => of(state('SignedIn'));
      await hears(SIGNED_IN);

      expect([name(), reads]).toEqual(['SignedIn', 1]);
    });

    it('comes to rest: windows that hear of it have nothing more to tell', async () => {
      await signedOutWindow();
      read = () => of(state('SignedIn'));
      await hears(SIGNED_IN);
      await hears(SIGNED_IN);

      expect([channel().sent, reads]).toEqual([[SIGNED_IN], 2]);
    });

    it('is nothing to a window that only opened the channel, as the house does', async () => {
      await create(false);
      read = () => of(state('SignedOut'));
      session.load().subscribe();
      TestBed.inject(KcShellSignOutService).start({ windows: 'test.sign-out', endSession: () => NEVER, showSignedOut: () => undefined });
      await tickShell();
      reads = 0;
      await hears(SIGNED_IN);

      expect([name(), reads]).toEqual(['SignedOut', 0]);
    });

    it('read too late is neither believed nor told after a sign-out', async () => {
      await signedOutWindow();
      const old = new Subject<SessionState>();
      read = () => old;
      await hears(SIGNED_IN);
      read = () => of(state('SignedOut'));
      session.signOut().subscribe();
      old.next(state('SignedIn'));
      void TestBed.inject(KcLinkedSignInService).afterUnauthorized();
      await tickShell();

      expect([name(), channel().sent]).toEqual(['SignedOut', [LEAVING, ENDED]]);
      context.http.expectNone(START_URL);
    });

    it('read before a newer end was heard of is not believed while that end is being read, and allows no silent sign-in', async () => {
      await signedOutWindow();
      const old = new Subject<SessionState>();
      const newer = new Subject<SessionState>();
      session.markSignedOut();
      read = () => old;
      session.load().subscribe();
      read = () => newer;
      await hears(ENDED);
      old.next(state('SignedIn'));
      expect([name(), channel().sent]).toEqual(['SignedOut', []]);

      newer.next(state('SignedOut'));
      void TestBed.inject(KcLinkedSignInService).afterUnauthorized();
      await tickShell();
      context.http.expectNone(START_URL);
    });

    it('takes nothing from a window that is signed in', async () => {
      await create();
      await hears(SIGNED_IN);

      expect([name(), left, ends, reads, logouts]).toEqual(['SignedIn', 0, 0, 1, 0]);
      expect(channel().sent).toEqual([]);
    });

    it.each([
      ['still signed out', () => of(state('SignedOut'))],
      ['unreadable', () => failure(503)],
    ])('that the server does not know of leaves a window signed out with the state %s', async (_name, answer) => {
      await signedOutWindow();
      read = answer;
      await hears(SIGNED_IN);

      expect([name(), left]).toEqual(['SignedOut', 0]);
      expect(channel().sent).toEqual([]);
    });
  });

  it('uses a name of its own for each app', async () => {
    await create();

    expect(FakeChannel.opened.map((opened) => opened.name)).toEqual(['test.sign-out']);
  });

  it('leaves an app that does not take part as it was', async () => {
    await create(false);
    session.signOut().subscribe();
    await tickShell();

    expect(FakeChannel.opened).toEqual([]);
    expect([logouts, reads, left]).toEqual([1, 1, 1]);
  });
});
