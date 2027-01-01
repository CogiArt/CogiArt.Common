// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { settle, textOf } from '../testing/dom.testing';
import { KcSignOutWindowsService } from '../auth/linked-sign-in/kc-sign-out-windows.service';
import { configureHouseReturn, HOUSE_PAGE, HouseReturnContext } from './house-return.testing';
import { KcHouseReturnComponent } from './kc-house-return.component';

const ATTEMPT = 'b'.repeat(32);
const RELEASE = 'R'.repeat(43);
const VALUE = 'd'.repeat(32);
const REQUEST = 'cogiart-signin1.request~1';
const FINISH = '/api/app-link/sign-in/finish';
const FRESH_START = '/api/app-link/sign-in/fresh/start';
const START = '/api/app-link/sign-in/start';
const SOURCE = '/api/app-link/sign-in/source';
const SESSION = '/api/session';

describe('KcHouseReturnComponent', () => {
  let context: HouseReturnContext;
  let fixture: ComponentFixture<KcHouseReturnComponent>;

  const create = async (hash: string): Promise<void> => {
    context = configureHouseReturn({ hash });
    fixture = TestBed.createComponent(KcHouseReturnComponent);
    fixture.detectChanges();
    context.http.match(SOURCE).forEach((call) => call.flush({ name: 'Our house', returnOrigin: null }));
    await settle(fixture);
  };
  const text = (): string => textOf(fixture.nativeElement as Element);
  const click = async (id: string): Promise<void> => {
    (fixture.nativeElement as Element).querySelector<HTMLButtonElement>(`#${id}`)!.click();
    await settle(fixture);
  };
  const finish = async (body: object | null, status = 204): Promise<void> => {
    const call = context.http.expectOne(FINISH);
    expect(call.request.body).toEqual({ attemptId: ATTEMPT, release: RELEASE });
    call.flush(body, { status, statusText: 'x' });
    await settle(fixture);
  };

  beforeEach(() => globalThis.sessionStorage.clear());
  afterEach(() => {
    context.http.verify();
    globalThis.sessionStorage.clear();
    TestBed.resetTestingModule();
  });

  it('finishes a sign-in, loads the session and goes to the wanted page', async () => {
    globalThis.sessionStorage.setItem('kc-house-wanted', '/notes?open=1');
    await create(`#kc1=${ATTEMPT}.${RELEASE}`);
    const go = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    await finish(null);
    context.http.expectOne(SESSION).flush({ state: 'SignedIn' });
    await settle(fixture);

    expect(go).toHaveBeenCalledWith('/notes?open=1', { replaceUrl: true });
    expect(globalThis.sessionStorage.length).toBe(0);
  });

  it.each([
    ['tells the other windows of the app of the new session', { state: 'SignedIn' }, 200, 1],
    ['tells them nothing when the server knows of none', { state: 'SignedOut' }, 200, 0],
    ['tells them nothing when the state cannot be read', null, 503, 0],
  ])('%s', async (_name, body, status, told) => {
    await create(`#kc1=${ATTEMPT}.${RELEASE}`);
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const say = vi.spyOn(TestBed.inject(KcSignOutWindowsService), 'saySignedIn');
    localStorage.setItem('test.signed-out-by-person', '1');

    await finish(null);
    context.http.expectOne(SESSION).flush(body, { status, statusText: 'x' });
    await settle(fixture);

    expect(say).toHaveBeenCalledTimes(told);
    expect(localStorage.getItem('test.signed-out-by-person')).toBe(told === 1 ? null : '1');
  });

  it.each(['//other.example', '/\\other', '\\\\other.example', 'https://other.example', 'javascript:alert(1)', '/from-house'])('ignores the kept path %s and goes to the start page', async (path) => {
    globalThis.sessionStorage.setItem('kc-house-wanted', path);
    await create(`#kc1=${ATTEMPT}.${RELEASE}`);
    const go = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    await finish(null);
    context.http.expectOne(SESSION).flush({ state: 'SignedIn' });
    await settle(fixture);

    expect(go).toHaveBeenCalledWith('/', { replaceUrl: true });
  });

  it('tells the waiting dialog of a proof by the attempt alone and closes', async () => {
    await create(`#kc1=${ATTEMPT}.${RELEASE}`);

    await finish({ kind: 'fresh' }, 200);

    expect(context.posted).toEqual([{ type: 'fresh', attemptId: ATTEMPT }]);
    expect(context.closed()).toBe(true);
    expect(text()).toContain('Done. You can close this window.');
  });

  it('says that nothing was allowed after a refusal, calls nothing and drops the kept page', async () => {
    globalThis.sessionStorage.setItem('kc-house-wanted', '/notes');
    await create(`#kc1=${ATTEMPT}.refused`);

    expect(text()).toContain('Nothing was allowed.');
    expect(globalThis.sessionStorage.length).toBe(0);
    context.http.expectNone(FINISH);
  });

  it.each(['', '#kc1=x', `#kc1=${ATTEMPT}.short`])('takes %s for a sign-in that is no longer valid', async (hash) => {
    await create(hash);

    expect(text()).toContain('no longer valid');
    context.http.expectNone(FINISH);
    context.http.expectNone(FRESH_START);
  });

  it.each<[number, object | null, string]>([
    [409, { reason: 'start-again' }, 'no longer valid'],
    [400, null, 'no longer valid'],
    [500, null, 'no longer valid'],
    [502, null, 'cannot be reached'],
    [503, null, 'cannot be reached'],
    [504, null, 'cannot be reached'],
    [0, null, 'cannot be reached'],
    [409, { reason: 'link-ended' }, 'was ended'],
    [429, null, 'Too many'],
  ])('says why finishing failed and keeps the page only where the owner can go on: %i %o', async (status, body, expected) => {
    globalThis.sessionStorage.setItem('kc-house-wanted', '/notes');
    await create(`#kc1=${ATTEMPT}.${RELEASE}`);

    await finish(body, status);

    expect(text()).toContain(expected);
    expect(globalThis.sessionStorage.length).toBe(expected === 'cannot be reached' || expected === 'no longer valid' ? 1 : 0);
  });

  it('repeats the same finish after the house could not be reached', async () => {
    globalThis.sessionStorage.setItem('kc-house-wanted', '/notes');
    await create(`#kc1=${ATTEMPT}.${RELEASE}`);
    await finish({ reason: 'unreachable' }, 409);
    expect(text()).toContain('cannot be reached');
    expect(globalThis.sessionStorage.getItem('kc-house-wanted')).toBe('/notes');

    await click('kc-house-retry');

    await finish({ reason: 'start-again' }, 409);
  });

  it.each<[number, object | null, string]>([
    [409, { reason: 'link-ended' }, 'was ended'],
    [429, null, 'Too many'],
  ])('keeps the own text of %i over the one about the emergency sign-in', async (status, body, expected) => {
    await create(`#kc1=${ATTEMPT}.${RELEASE}.restricted`);

    await finish(body, status);

    expect(text()).toContain(expected);
    expect(text()).not.toContain('recovery code');
  });

  it('explains an emergency sign-in only when finishing fails', async () => {
    await create(`#kc1=${ATTEMPT}.${RELEASE}.restricted`);
    expect(text()).not.toContain('recovery code');

    await finish({ reason: 'start-again' }, 409);

    expect(text()).toContain('recovery code');
  });

  describe('opened for a proof', () => {
    beforeEach(() => vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] }));
    afterEach(() => vi.useRealTimers());

    const start = async (): Promise<void> => {
      context = configureHouseReturn({ hash: `#start.${VALUE}` });
      fixture = TestBed.createComponent(KcHouseReturnComponent);
      fixture.detectChanges();
      context.http.match(SOURCE).forEach((call) => call.flush({ name: 'Our house', returnOrigin: null }));
    };
    const answerStart = async (): Promise<void> => {
      const dashed = `${'b'.repeat(8)}-${'B'.repeat(4)}-${'b'.repeat(4)}-${'b'.repeat(4)}-${'b'.repeat(12)}`;
      context.http.expectOne(FRESH_START).flush({ attemptId: dashed, request: REQUEST, housePage: HOUSE_PAGE });
      await vi.advanceTimersByTimeAsync(0);
    };

    it('goes on by itself when the dialog that waits for the value says yes, and tells it the attempt first', async () => {
      await start();
      expect(context.posted).toEqual([{ type: 'who', value: VALUE }]);

      context.hear({ type: 'yes', value: 'e'.repeat(32) });
      context.http.expectNone(FRESH_START);
      context.hear({ type: 'yes', value: VALUE });
      context.hear({ type: 'yes', value: VALUE });
      await answerStart();

      expect(context.posted.at(-1)).toEqual({ type: 'started', value: VALUE, attemptId: ATTEMPT });
      expect(context.went).toEqual([`replace ${HOUSE_PAGE}#${REQUEST}`]);
    });

    it('still goes on by itself when the waiting dialog answers late, and says that it works until then', async () => {
      await start();
      await vi.advanceTimersByTimeAsync(2900);
      fixture.detectChanges();
      expect(text()).toContain('One moment');
      context.hear({ type: 'yes', value: VALUE });
      await answerStart();

      expect(context.went).toEqual([`replace ${HOUSE_PAGE}#${REQUEST}`]);
    });

    it('waits for a click when no dialog answers in time', async () => {
      await start();
      await vi.advanceTimersByTimeAsync(3000);
      context.hear({ type: 'yes', value: VALUE });
      context.http.expectNone(FRESH_START);
      vi.useRealTimers();
      await settle(fixture);
      expect(text()).toContain('Continue to “Our house”');

      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
      (fixture.nativeElement as Element).querySelector<HTMLButtonElement>('#kc-house-continue')!.click();
      await answerStart();

      expect(context.went).toEqual([`replace ${HOUSE_PAGE}#${REQUEST}`]);
    });

    it.each<[number, object | null, string]>([
      [401, null, 'You are not signed in'],
      [403, { reason: 'restricted' }, 'recovery code'],
      [409, { reason: 'not-linked' }, 'not connected'],
    ])('says why the proof cannot start: %i', async (status, body, expected) => {
      await start();
      context.hear({ type: 'yes', value: VALUE });
      context.http.expectOne(FRESH_START).flush(body, { status, statusText: 'x' });
      vi.useRealTimers();
      await settle(fixture);

      expect(text()).toContain(expected);
      expect(context.went).toEqual([]);
    });

    it.each(['#start', '#start.abc'])('asks nobody and waits for the click without a usable value: %s', async (hash) => {
      context = configureHouseReturn({ hash });
      fixture = TestBed.createComponent(KcHouseReturnComponent);
      fixture.detectChanges();
      context.http.match(SOURCE).forEach((call) => call.flush({ name: 'Our house', returnOrigin: null }));

      expect(context.posted).toEqual([]);
      context.http.expectNone(FRESH_START);
      vi.useRealTimers();
      await settle(fixture);
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
      (fixture.nativeElement as Element).querySelector<HTMLButtonElement>('#kc-house-continue')!.click();
      await answerStart();

      expect(context.went).toEqual([`replace ${HOUSE_PAGE}#${REQUEST}`]);
      expect(context.posted).toEqual([]);
    });

    it('starts no proof inside the client shell', async () => {
      context = configureHouseReturn({ hash: `#start.${VALUE}`, shell: true });
      fixture = TestBed.createComponent(KcHouseReturnComponent);
      fixture.detectChanges();
      context.http.match(SOURCE).forEach((call) => call.flush({ name: 'Our house', returnOrigin: null }));

      context.hear({ type: 'yes', value: VALUE });

      context.http.expectNone(FRESH_START);
      expect(context.went).toEqual([]);
    });

    it('goes only to the address of a house page', async () => {
      await start();
      context.hear({ type: 'yes', value: VALUE });
      context.http.expectOne(FRESH_START).flush({ attemptId: ATTEMPT, request: REQUEST, housePage: 'http://other.example/allow' });
      await vi.advanceTimersByTimeAsync(0);

      expect(context.went).toEqual([]);
    });
  });

  describe('after a sign-in that is no longer valid', () => {
    const button = (): HTMLButtonElement | null => (fixture.nativeElement as Element).querySelector('#kc-house-again');
    const answerSession = async (state: string): Promise<void> => {
      context.http.expectOne(SESSION).flush({ state });
      await settle(fixture);
    };
    const answer = async (url: string): Promise<void> => {
      context.http.expectOne(url).flush({ attemptId: ATTEMPT, request: REQUEST, housePage: HOUSE_PAGE });
      await settle(fixture);
    };

    it.each(['', `#kc1=${ATTEMPT}.${RELEASE}`])('offers to sign in again and starts nothing by itself: %s', async (hash) => {
      await create(hash);
      if (hash !== '') await finish({ reason: 'start-again' }, 409);

      expect(button()?.textContent?.trim()).toBe('Sign in again');
      expect(text()).toContain('Back to the app');
      context.http.expectNone(SESSION);
      context.http.expectNone(START);
      context.http.expectNone(FRESH_START);
      expect(context.went).toEqual([]);
    });

    it('signs in at the house when the session is gone and keeps the wanted page', async () => {
      globalThis.sessionStorage.setItem('kc-house-wanted', '/notes?open=1');
      await create(`#kc1=${ATTEMPT}.${RELEASE}`);
      await finish({ reason: 'start-again' }, 409);

      await click('kc-house-again');
      await answerSession('SignedOut');
      await answer(START);

      expect(context.went).toEqual([`replace ${HOUSE_PAGE}#${REQUEST}`]);
      expect(globalThis.sessionStorage.getItem('kc-house-wanted')).toBe('/notes?open=1');
      expect(context.posted).toEqual([]);
    });

    it('starts the proof anew while the session lives, and names no waiting dialog it does not know', async () => {
      await create(`#kc1=${ATTEMPT}.${RELEASE}`);
      await finish({ reason: 'start-again' }, 409);

      await click('kc-house-again');
      await answerSession('SignedIn');
      await answer(FRESH_START);

      context.http.expectNone(START);
      expect(context.went).toEqual([`replace ${HOUSE_PAGE}#${REQUEST}`]);
      expect(context.posted).toEqual([]);
    });

    it('never names the waiting dialog a proof begun here, so no change is repeated by itself', async () => {
      context = configureHouseReturn({ hash: `#start.${VALUE}` });
      fixture = TestBed.createComponent(KcHouseReturnComponent);
      fixture.detectChanges();
      context.http.match(SOURCE).forEach((call) => call.flush({ name: 'Our house', returnOrigin: null }));
      context.hear({ type: 'yes', value: VALUE });
      context.http.expectOne(FRESH_START).flush({ reason: 'start-again' }, { status: 409, statusText: 'x' });
      await settle(fixture);

      await click('kc-house-again');
      await answerSession('SignedIn');
      await answer(FRESH_START);

      expect(context.went).toEqual([`replace ${HOUSE_PAGE}#${REQUEST}`]);
      expect(context.posted).toEqual([{ type: 'who', value: VALUE }]);
    });

    it.each(['https://other.example/x', '//other.example', '\\\\other.example', '/\\other.example', 'javascript:alert(1)', 'data:text/html,x', ' /notes', '/from-house'])(
      'takes only a path of the app along to the host name the house knows, not %j',
      async (path) => {
        globalThis.sessionStorage.setItem('kc-house-wanted', path);
        context = configureHouseReturn({ search: `?returnUrl=${encodeURIComponent(path)}` });
        fixture = TestBed.createComponent(KcHouseReturnComponent);
        fixture.detectChanges();
        context.http.expectOne(SOURCE).flush({ name: 'Our house', returnOrigin: 'http://localhost:5100' });
        await settle(fixture);

        await click('kc-house-again');
        await answerSession('SignedOut');

        expect(context.went).toEqual(['replace http://localhost:5100/']);
      },
    );

    it('starts only once for two clicks', async () => {
      await create('');

      button()!.click();
      button()?.click();
      await settle(fixture);
      await answerSession('SignedOut');
      await answer(START);

      expect(context.went.length).toBe(1);
    });

    it('keeps the button and the wanted page when the app does not answer', async () => {
      globalThis.sessionStorage.setItem('kc-house-wanted', '/notes');
      await create('');

      await click('kc-house-again');
      context.http.expectOne(SESSION).flush(null, { status: 0, statusText: 'x' });
      await settle(fixture);

      expect(text()).toContain('cannot be reached');
      expect(button()).not.toBeNull();
      context.http.expectNone(START);
      expect(globalThis.sessionStorage.getItem('kc-house-wanted')).toBe('/notes');
    });

    it.each<[number, object | null, string, boolean]>([
      [503, null, 'cannot be reached', true],
      [409, { reason: 'start-again' }, 'no longer valid', true],
      [429, null, 'Too many', false],
    ])('says why the sign-in cannot start: %i', async (status, body, expected, again) => {
      await create('');

      await click('kc-house-again');
      await answerSession('SignedOut');
      context.http.expectOne(START).flush(body, { status, statusText: 'x' });
      await settle(fixture);

      expect(text()).toContain(expected);
      expect(button() !== null).toBe(again);
      expect(context.went).toEqual([]);
    });

    it.each<[string | null, string]>([
      ['/notes', '/notes'],
      ['/notes?open=1#last', '/notes?open=1#last'],
      [null, '/'],
    ])('moves to the wanted page under the host name the house knows: %s', async (kept, target) => {
      if (kept !== null) globalThis.sessionStorage.setItem('kc-house-wanted', kept);
      context = configureHouseReturn({});
      fixture = TestBed.createComponent(KcHouseReturnComponent);
      fixture.detectChanges();
      context.http.expectOne(SOURCE).flush({ name: 'Our house', returnOrigin: 'http://localhost:5100' });
      await settle(fixture);

      await click('kc-house-again');
      await answerSession('SignedOut');

      context.http.expectNone(START);
      expect(context.went).toEqual([`replace http://localhost:5100${target}`]);
    });

    it('offers no button inside the client shell', async () => {
      context = configureHouseReturn({ shell: true });
      fixture = TestBed.createComponent(KcHouseReturnComponent);
      fixture.detectChanges();
      context.http.match(SOURCE).forEach((call) => call.flush({ name: 'Our house', returnOrigin: null }));
      await settle(fixture);

      expect(text()).toContain('no longer valid');
      expect(button()).toBeNull();
    });

    it('offers no button after an emergency sign-in that failed', async () => {
      await create(`#kc1=${ATTEMPT}.${RELEASE}.restricted`);

      await finish({ reason: 'start-again' }, 409);

      expect(button()).toBeNull();
    });
  });

  it('keeps the release out of storage and log', async () => {
    const logs = (['log', 'info', 'warn', 'error', 'debug'] as const).map((level) => vi.spyOn(console, level));
    const stored = vi.spyOn(Storage.prototype, 'setItem');
    await create(`#kc1=${ATTEMPT}.${RELEASE}`);

    await finish({ reason: 'start-again' }, 409);

    expect(stored).not.toHaveBeenCalled();
    for (const log of logs) expect(log).not.toHaveBeenCalled();
    vi.restoreAllMocks();
  });
  it('keeps its card off the edges of the screen', async () => {
    await create('');

    const style = getComputedStyle(fixture.nativeElement as HTMLElement);
    for (const side of [style.paddingTop, style.paddingLeft, style.paddingRight]) expect(side).toContain('--space');
  });

});
