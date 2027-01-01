// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Observable, of, Subject, throwError } from 'rxjs';
import { KcSessionEndService, KcShellBridgeService, KcUnsavedInputService } from '../../core';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KcShellSignOutService } from './kc-shell-sign-out.service';
import { KcSignInPhase } from './kc-sign-in-phase.constants';
import { KC_SHOW_SIGNED_OUT_DELAY_MS, KC_SIGN_OUT_WAIT_MS, KC_SIGNED_OUT_RETRY_DELAYS_MS } from './kc-shell-sign-out.constants';
import { KcSignInAnswerService } from './kc-sign-in-answer.service';
import { configureLinkedSignIn, LinkedSignInContext, LinkedSignInShell, LISTEN, post, signInAddresses, START_URL, tickShell } from './linked-sign-in.testing';

const SIGNED_OUT = '/__shell/signed-out';
const failure = (status: number): Observable<never> => throwError(() => new HttpErrorResponse({ status }));

describe('KcShellSignOutService', () => {
  let context: LinkedSignInContext;
  let service: KcShellSignOutService;
  let session: () => Observable<unknown>;
  let ended: number;
  let shown: number;

  const create = async (shell?: LinkedSignInShell): Promise<void> => {
    context = configureLinkedSignIn(shell);
    service = TestBed.inject(KcShellSignOutService);
    session = () => of(undefined);
    ended = 0;
    shown = 0;
    service.start({
      endSession: () => {
        ended++;
        return session();
      },
      showSignedOut: () => shown++,
    });
    await tickShell();
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    context.http.verify();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('listens, ends the own session first and then reports the sign-out', async () => {
    await create();
    expect(context.shell.navigations).toEqual([LISTEN]);

    expect(await service.signOut()).toBe(true);
    await tickShell();

    expect([ended, shown]).toEqual([1, 1]);
    expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT]);
  });

  it('reports nothing when the server could not be reached', async () => {
    await create();
    session = () => failure(0);

    expect(await service.signOut()).toBe(false);

    expect(shown).toBe(0);
    expect(signInAddresses(context.shell)).toEqual([]);
  });

  it('keeps the page after its own sign-out too while input is unsaved', async () => {
    await create();
    TestBed.inject(KcUnsavedInputService).register({ input: () => true });

    expect(await service.signOut()).toBe(true);

    expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT]);
    expect(service.holding()).toBe(true);
    expect(shown).toBe(0);
  });

  describe('secret values on the page', () => {
    let secret: WritableSignal<string>;
    let text: WritableSignal<string>;

    const page = async (): Promise<void> => {
      await create();
      secret = signal('typed');
      text = signal('');
      TestBed.inject(KcSessionEndService).leaving.subscribe(() => secret.set(''));
      const unsaved = TestBed.inject(KcUnsavedInputService);
      unsaved.register({ once: () => secret() !== '' });
      unsaved.register({ input: () => text() !== '' });
    };
    const waits = (ms: number): Promise<unknown> => vi.advanceTimersByTimeAsync(ms);

    it('go with the click, while the server still says nothing, and also when they come during the wait', async () => {
      await page();
      session = () => new Subject<void>();
      const done = service.signOut();
      expect([secret(), service.holding()]).toEqual(['', false]);

      secret.set('answered late');
      await waits(KC_SIGN_OUT_WAIT_MS);

      expect(await done).toBe(false);
      expect(secret()).toBe('');
    });

    it('alone hold no page and need no notice', async () => {
      await page();

      expect(await service.signOut()).toBe(true);
      await tickShell();

      expect([service.holding(), service.keptSignedOut(), shown]).toEqual([false, false, 1]);
    });

    it('go beside other text, which stays; the notice comes only when the session has ended', async () => {
      await page();
      text.set('half a letter');
      const logout = new Subject<void>();
      session = () => logout;
      const done = service.signOut();
      expect([secret(), text(), service.holding(), service.keptSignedOut()]).toEqual(['', 'half a letter', true, false]);

      logout.complete();
      await done;

      expect([service.holding(), service.keptSignedOut(), shown]).toEqual([true, true, 0]);
      service.release();
      expect(service.keptSignedOut()).toBe(false);
    });

    it.each([0, 500])('typed after the click stay when the server refuses with %s, and no notice comes', async (status) => {
      await page();
      text.set('half a letter');
      const logout = new Subject<void>();
      session = () => logout;
      const done = service.signOut();
      secret.set('typed again');
      logout.error(new HttpErrorResponse({ status }));

      expect(await done).toBe(false);
      expect([secret(), text(), service.holding(), service.keptSignedOut()]).toEqual(['typed again', 'half a letter', false, false]);
    });

    it('go at a sign-out elsewhere at once; what is typed during the retries stays until the session has ended', async () => {
      await page();
      session = () => (ended <= 2 ? failure(0) : of(undefined));

      await post(context.shell, { type: 'signed-out', ref: '12' });
      expect(secret()).toBe('');
      secret.set('typed again');
      await waits(KC_SIGNED_OUT_RETRY_DELAYS_MS[0]);
      expect([ended, secret()]).toEqual([2, 'typed again']);

      await waits(KC_SIGNED_OUT_RETRY_DELAYS_MS[1]);
      expect([ended, secret()]).toEqual([3, '']);
    });
  });

  it('never claims on signed-out that the person is signed out while the server stays silent, also not at the retries', async () => {
    await create();
    TestBed.inject(KcUnsavedInputService).register({ input: () => true });
    session = () => (ended <= 2 ? new Subject<void>() : of(undefined));
    const claims: boolean[] = [];
    const until = async (ms: number): Promise<void> => {
      for (let passed = 0; passed < ms; passed += 100) {
        claims.push(service.keptSignedOut());
        await vi.advanceTimersByTimeAsync(100);
      }
    };

    await post(context.shell, { type: 'signed-out', ref: '12' });
    await until(2 * KC_SIGN_OUT_WAIT_MS + KC_SIGNED_OUT_RETRY_DELAYS_MS[0]);
    expect(ended).toBe(2);
    expect(claims).not.toContain(true);

    await until(KC_SIGNED_OUT_RETRY_DELAYS_MS[1] + 100);
    expect([ended, service.keptSignedOut()]).toEqual([3, true]);
  });

  it('asks nothing silently after its own sign-out', async () => {
    await create();
    await service.signOut();

    await TestBed.inject(KcLinkedSignInService).afterUnauthorized();

    context.http.expectNone(START_URL);
  });

  it.each<[string, LinkedSignInShell]>([
    ['a plain browser', { contract: null }],
    ['a shell without signIn', { signIn: false }],
  ])('signs out without any shell address in %s', async (_name, shell) => {
    await create(shell);

    expect(await service.signOut()).toBe(true);

    expect(shown).toBe(1);
    expect(context.shell.navigations).toEqual([]);
  });

  it.each([
    ['a session', () => of(undefined)],
    ['no session', () => failure(401)],
  ])('follows a sign-out elsewhere with %s and confirms it', async (_name, end) => {
    await create();
    session = end;

    await post(context.shell, { type: 'signed-out', ref: '12' });

    expect(shown).toBe(1);
    expect(signInAddresses(context.shell)).toEqual([`${SIGNED_OUT}?done=12`]);
  });

  it('only confirms when the shell tells the app that signed out itself, so there is no loop', async () => {
    await create();
    await service.signOut();
    session = () => failure(401);

    await post(context.shell, { type: 'signed-out', ref: 'k9Qx' });
    await post(context.shell, { type: 'signed-out', ref: 'm2Zr' });

    expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT, `${SIGNED_OUT}?done=k9Qx`, `${SIGNED_OUT}?done=m2Zr`]);
  });

  it('returns a random ref unchanged', async () => {
    await create();

    await post(context.shell, { type: 'signed-out', ref: 'Zq+9/x=_-7f' });

    const [address] = signInAddresses(context.shell);
    expect(new URL(address, 'http://127.0.0.1').searchParams.get('done')).toBe('Zq+9/x=_-7f');
  });

  it('follows a sign-out that came before the app had started the service', async () => {
    context = configureLinkedSignIn();
    service = TestBed.inject(KcShellSignOutService);
    TestBed.inject(KcShellBridgeService).start();
    await tickShell();
    await post(context.shell, { type: 'signed-out', ref: 'early' });

    service.start({ endSession: () => of(undefined), showSignedOut: () => undefined });
    await tickShell();

    expect(signInAddresses(context.shell)).toEqual([`${SIGNED_OUT}?done=early`]);
  });

  it.each([0, 500])('does not confirm when ending the session fails with %s', async (status) => {
    await create();
    session = () => failure(status);

    await post(context.shell, { type: 'signed-out', ref: '12' });

    expect(shown).toBe(0);
    expect(service.holding()).toBe(false);
    expect(signInAddresses(context.shell)).toEqual([]);
  });

  it('confirms but keeps the page while input is unsaved, without asking the browser question', async () => {
    await create();
    TestBed.inject(KcUnsavedInputService).register({ input: () => true });
    TestBed.tick();

    await post(context.shell, { type: 'signed-out', ref: '12' });

    expect(signInAddresses(context.shell)).toEqual([`${SIGNED_OUT}?done=12`]);
    expect(context.shell.asked).toEqual([]);
    expect(service.holding()).toBe(true);
    expect(shown).toBe(0);

    service.release();
    service.release();
    expect(service.holding()).toBe(false);
    await tickShell();
    expect(shown).toBe(1);
  });

  describe('the app is shown as signed out in a later task than the signal', () => {
    const notBefore = async (): Promise<void> => {
      expect(shown).toBe(0);
      await vi.advanceTimersByTimeAsync(KC_SHOW_SIGNED_OUT_DELAY_MS - 1);
      expect(shown).toBe(0);
      await vi.advanceTimersByTimeAsync(1);
      expect(shown).toBe(1);
    };

    it('after its own sign-out', async () => {
      await create();

      await service.signOut();

      expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT]);
      await notBefore();
    });

    it('after a sign-out elsewhere', async () => {
      await create();

      context.shell.post({ kc: 2, type: 'signed-out', ref: '12' });
      await vi.advanceTimersByTimeAsync(0);

      expect(signInAddresses(context.shell)).toEqual([`${SIGNED_OUT}?done=12`]);
      await notBefore();
    });

    it('after release', async () => {
      await create();
      TestBed.inject(KcUnsavedInputService).register({ input: () => true });
      await service.signOut();
      await tickShell();

      service.release();

      await notBefore();
    });

    it('not before the signal when release comes while the session is still being ended', async () => {
      await create();
      TestBed.inject(KcUnsavedInputService).register({ input: () => true });
      const logout = new Subject<void>();
      session = () => logout;
      const done = service.signOut();

      service.release();
      await tickShell();
      expect(shown).toBe(0);

      logout.next();
      logout.complete();
      await done;
      expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT]);
      await notBefore();
    });
  });

  describe('when the server says nothing', () => {
    const waits = (ms: number): Promise<unknown> => vi.advanceTimersByTimeAsync(ms);
    let logout: Subject<void>;
    beforeEach(async () => {
      await create();
      logout = new Subject<void>();
      session = () => logout;
    });

    it('ends its own sign-out after a while, reports nothing and does not claim that the person is signed in', async () => {
      TestBed.inject(KcUnsavedInputService).register({ input: () => true });
      let done: boolean | undefined;
      void service.signOut().then((value) => (done = value));
      await waits(KC_SIGN_OUT_WAIT_MS - 1);
      expect(done).toBeUndefined();
      await waits(1);

      expect(done).toBe(false);
      expect(service.holding()).toBe(false);
      expect(shown).toBe(0);
      expect(signInAddresses(context.shell)).toEqual([]);
      expect(TestBed.inject(KcLinkedSignInService).phase()).toBe(KcSignInPhase.NEEDS_PERSON);
    });

    it('signs nobody in again silently when the server ended the session after all', async () => {
      void service.signOut();
      await waits(KC_SIGN_OUT_WAIT_MS);

      expect(await TestBed.inject(KcLinkedSignInService).afterUnauthorized()).toBe(false);
      context.http.expectNone(START_URL);
    });

    it('asks for nothing silently when the window gets the focus, until the person signs in', async () => {
      const linked = TestBed.inject(KcLinkedSignInService);
      void service.signOut();
      await waits(KC_SIGN_OUT_WAIT_MS);

      expect(await linked.retryQuietly()).toBe(false);
      expect(await linked.open()).toBe(false);
      expect(await linked.retryQuietly()).toBe(false);
      context.http.expectNone(START_URL);

      void linked.signIn();
      context.http.expectOne(START_URL).flush(null, { status: 503, statusText: 'x' });
      await waits(0);
      void linked.retryQuietly();
      context.http.expectOne(START_URL);
    });

    it.each<[string, () => Observable<unknown>]>([
      ['is answered at last', () => of(undefined)],
      ['clearly fails', () => failure(0)],
    ])('lets the focus ask again once a further sign-out %s', async (_name, end) => {
      const linked = TestBed.inject(KcLinkedSignInService);
      void service.signOut();
      await waits(KC_SIGN_OUT_WAIT_MS);
      session = end;
      await service.signOut();

      void linked.open();
      void linked.retryQuietly();
      context.http.expectOne(START_URL);
    });

    it('leaves the request on its way, and an answer after that changes nothing', async () => {
      void service.signOut();
      await waits(KC_SIGN_OUT_WAIT_MS);
      expect(logout.observed).toBe(true);

      logout.next();
      logout.complete();
      await waits(60_000);

      expect([ended, shown]).toEqual([1, 0]);
      expect(signInAddresses(context.shell)).toEqual([]);
    });

    it('can be asked to sign out again', async () => {
      void service.signOut();
      await waits(KC_SIGN_OUT_WAIT_MS);
      session = () => failure(401);

      expect(await service.signOut()).toBe(true);
      expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT]);
    });

    it('tries again by itself on signed-out, and confirms once', async () => {
      session = () => (ended === 1 ? logout : of(undefined));

      await post(context.shell, { type: 'signed-out', ref: '12' });
      await waits(KC_SIGN_OUT_WAIT_MS);
      expect(signInAddresses(context.shell)).toEqual([]);
      await waits(KC_SIGNED_OUT_RETRY_DELAYS_MS[0]);
      expect(signInAddresses(context.shell)).toEqual([`${SIGNED_OUT}?done=12`]);

      logout.next();
      logout.complete();
      await waits(60_000);
      expect([ended, shown]).toEqual([2, 1]);
      expect(signInAddresses(context.shell)).toEqual([`${SIGNED_OUT}?done=12`]);
    });

    it('gives up on signed-out after a few times', async () => {
      await post(context.shell, { type: 'signed-out', ref: '12' });
      await waits(120_000);

      expect(ended).toBe(1 + KC_SIGNED_OUT_RETRY_DELAYS_MS.length);
      expect(signInAddresses(context.shell)).toEqual([]);
    });
  });

  describe('when the server cannot be reached on signed-out', () => {
    const signedOut = (ref = '12'): Promise<void> => post(context.shell, { type: 'signed-out', ref });
    const later = async (): Promise<void> => {
      await vi.advanceTimersByTimeAsync(60_000);
    };
    const unreachable = async (failures: number): Promise<void> => {
      await create();
      session = () => (ended <= failures ? failure(0) : of(undefined));
    };

    it('tries again by itself and confirms only after success', async () => {
      await unreachable(2);

      await signedOut();
      expect(signInAddresses(context.shell)).toEqual([]);
      await later();

      expect([ended, shown]).toEqual([3, 1]);
      expect(signInAddresses(context.shell)).toEqual([`${SIGNED_OUT}?done=12`]);
    });

    it('gives up after a few times and tries again on the next message', async () => {
      await unreachable(Number.POSITIVE_INFINITY);

      await signedOut();
      await later();
      expect(ended).toBe(1 + KC_SIGNED_OUT_RETRY_DELAYS_MS.length);
      expect(signInAddresses(context.shell)).toEqual([]);

      await signedOut('13');
      expect(ended).toBe(2 + KC_SIGNED_OUT_RETRY_DELAYS_MS.length);
    });

    it('does not run the retries twice when the shell posts again', async () => {
      await unreachable(Number.POSITIVE_INFINITY);

      await signedOut();
      await signedOut('13');
      await later();

      expect(ended).toBe(2 + KC_SIGNED_OUT_RETRY_DELAYS_MS.length);
    });

    it('stops the retries after its own sign-out', async () => {
      await unreachable(1);
      await signedOut();

      await service.signOut();
      await later();

      expect(ended).toBe(2);
      expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT]);
    });

    it.each<[string, () => unknown]>([
      ['the app reports an own sign-in', () => TestBed.inject(KcLinkedSignInService).signedIn()],
      ['the sign-in page opens', () => TestBed.inject(KcLinkedSignInService).open()],
      ['the button is clicked', () => TestBed.inject(KcLinkedSignInService).signIn()],
      ['a 401 asks again', () => TestBed.inject(KcLinkedSignInService).afterUnauthorized()],
      ['the source app reports an own sign-in', () => TestBed.inject(KcSignInAnswerService).signedIn()],
    ])('never ends a session opened afterwards: %s', async (_name, opened) => {
      await unreachable(Number.POSITIVE_INFINITY);
      await signedOut();

      opened();
      await later();

      expect(ended).toBe(1);
      context.http.match(START_URL);
    });
  });
});
