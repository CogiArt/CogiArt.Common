// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { settle, textOf } from '../testing/dom.testing';
import { configureHouseReturn, HOUSE_PAGE, HouseReturnContext } from './house-return.testing';
import { KcHouseReturnComponent } from './kc-house-return.component';

const ATTEMPT = 'b'.repeat(32);
const RELEASE = 'R'.repeat(43);
const VALUE = 'd'.repeat(32);
const REQUEST = 'cogiart-signin1.request~1';
const FINISH = '/api/app-link/sign-in/finish';
const FRESH_START = '/api/app-link/sign-in/fresh/start';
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

  it.each(['//other.example', '/\\other', 'https://other.example', '/from-house'])('ignores the kept path %s and goes to the start page', async (path) => {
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
  ])('says why finishing failed and keeps the page only for another try: %i %o', async (status, body, expected) => {
    globalThis.sessionStorage.setItem('kc-house-wanted', '/notes');
    await create(`#kc1=${ATTEMPT}.${RELEASE}`);

    await finish(body, status);

    expect(text()).toContain(expected);
    expect(globalThis.sessionStorage.length).toBe(expected === 'cannot be reached' ? 1 : 0);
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
    expect(text()).not.toContain('emergency code');
  });

  it('explains an emergency sign-in only when finishing fails', async () => {
    await create(`#kc1=${ATTEMPT}.${RELEASE}.restricted`);
    expect(text()).not.toContain('emergency code');

    await finish({ reason: 'start-again' }, 409);

    expect(text()).toContain('emergency code');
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
      [403, { reason: 'restricted' }, 'emergency code'],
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

  it('keeps the release out of storage and log', async () => {
    const logs = (['log', 'info', 'warn', 'error', 'debug'] as const).map((level) => vi.spyOn(console, level));
    const stored = vi.spyOn(Storage.prototype, 'setItem');
    await create(`#kc1=${ATTEMPT}.${RELEASE}`);

    await finish({ reason: 'start-again' }, 409);

    expect(stored).not.toHaveBeenCalled();
    for (const log of logs) expect(log).not.toHaveBeenCalled();
    vi.restoreAllMocks();
  });
});
