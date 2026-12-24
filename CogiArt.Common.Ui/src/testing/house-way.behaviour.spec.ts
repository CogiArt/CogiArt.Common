// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The cases the house page relies on, run against the service and against its stand-in. */
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse, HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { KC_HOUSE_CLOCK, KcHouseAnswer, KcHouseWayService } from '../house-way';
import { fakeHouseWay } from './house-way.testing';
import { kcTestConfig } from './kc-test-config.testing';

const BACK = 'https://app.example/from-house';
const DONE: KcHouseAnswer = { status: 'done', release: 'r'.repeat(43), returnAddress: BACK };

interface Driver {
  readonly way: KcHouseWayService;
  ask(method: 'approve' | 'approveFresh', said: KcHouseAnswer): Promise<KcHouseAnswer>;
  fail(method: 'approve' | 'approveFresh', status: number, headers: Record<string, string>): Promise<KcHouseAnswer>;
  refuse(): Promise<unknown>;
  left(): number;
  arrive(): boolean;
  expire(): void;
}

function service(start: 'request' | 'nothing'): Driver {
  let number = 0;
  let left = 0;
  let run = (): void => undefined;
  const location = { hash: '', href: 'https://house.example/allow', replace: () => void left++ };
  const history = { state: null, replaceState: () => (location.hash = '') };
  const view = { location, history };
  const fake = new Proxy(document, {
    get: (target, property) => {
      if (property === 'defaultView') return view;
      const value = Reflect.get(target, property) as unknown;
      return typeof value === 'function' ? value.bind(target) : value;
    },
  });
  const clock = (expire: () => void): (() => void) => {
    run = expire;
    return () => (run = () => undefined);
  };
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      provideRouter([{ path: '**', children: [] }]),
      kcTestConfig({}),
      { provide: DOCUMENT, useValue: fake },
      { provide: KC_HOUSE_CLOCK, useValue: clock },
    ],
  });
  const http = TestBed.inject(HttpTestingController);
  const way = TestBed.inject(KcHouseWayService);
  const arrive = (): boolean => {
    location.hash = `#cogiart-signin1.${'a'.repeat(32)}.${String(++number).padStart(32, '0')}.${'c'.repeat(64)}.open`;
    return way.takeFromAddress();
  };
  if (start === 'request') arrive();
  const answered = <T>(promise: Promise<T>, said: object): Promise<T> => {
    http.match(() => true).forEach((sent) => sent.flush(said));
    return promise;
  };
  return {
    way,
    ask: (method, said) => answered(way[method](), said),
    fail: (method, status, headers) => {
      const promise = way[method]();
      http.match(() => true).forEach((sent) => sent.flush(null, { status, statusText: 'x', headers }));
      return promise;
    },
    refuse: () => answered(way.refuse(), { returnAddress: BACK }),
    left: () => left,
    arrive,
    expire: () => run(),
  };
}

function standIn(start: 'request' | 'nothing'): Driver {
  const answers: (KcHouseAnswer | HttpErrorResponse)[] = [];
  const fake = fakeHouseWay({ answers, from: start === 'request' ? 'browser' : 'nothing' });
  if (start === 'request') fake.way.takeFromAddress();
  return {
    way: fake.way,
    ask: (method, said) => {
      answers.push(said);
      return fake.way[method]();
    },
    fail: (method, status, headers) => {
      answers.push(new HttpErrorResponse({ status, headers: new HttpHeaders(headers) }));
      return fake.way[method]();
    },
    refuse: () => fake.way.refuse(),
    left: () => fake.left.length,
    arrive: () => fake.arrive('open'),
    expire: () => fake.expire(),
  };
}

describe.each([
  ['KcHouseWayService', service],
  ['fakeHouseWay', standIn],
])('%s', (_name, create) => {
  it.each<KcHouseAnswer>([
    { status: 'paused' },
    { status: 'signed-out' },
    { status: 'ask', appName: 'Notes' },
    { status: 'refused', reason: 'wrong-app' },
    { ...DONE, returnAddress: null } as KcHouseAnswer,
    { ...DONE, release: 'refused' } as KcHouseAnswer,
  ])('stays after %o', async (said) => {
    const driver = create('request');

    driver.way.leave(await driver.ask('approve', said));

    expect(driver.left()).toBe(0);
  });

  it('leaves with the answer of the request, and as refused only after refuse', async () => {
    const driver = create('request');
    const answer = await driver.ask('approve', DONE);

    driver.way.leave('refused');
    driver.way.leave({ ...answer });
    expect(driver.left()).toBe(0);
    driver.way.leave(answer);
    expect(driver.way.shown()).toBeNull();
    expect(driver.arrive()).toBe(true);
    await driver.refuse();
    driver.way.leave('refused');

    expect(driver.left()).toBe(2);
  });

  it('has nothing to answer without a request in the address', async () => {
    const driver = create('nothing');

    expect(driver.way.takeFromAddress()).toBe(false);
    expect(driver.way.shown()).toBeNull();
    await expect(driver.way.approve()).rejects.toThrow();
    await expect(driver.way.refuse()).rejects.toThrow();
    driver.way.leave('refused');
    expect(driver.left()).toBe(0);
  });

  it('keeps an unanswered request from the address, and takes a further one only after the answer', async () => {
    const driver = create('request');
    const first = driver.way.shown();

    expect(driver.arrive()).toBe(false);
    await driver.ask('approve', { status: 'ask', appName: 'Notes' });
    expect(driver.arrive()).toBe(false);
    expect(driver.way.shown()).toBe(first);
    await driver.ask('approve', { status: 'paused' });

    expect(driver.arrive()).toBe(true);
    expect(driver.way.shown()).not.toBe(first);
  });

  it.each<KcHouseAnswer>([DONE, { status: 'paused' }, { status: 'refused', reason: 'not-allowed' }])('is held until the answer %o', async (said) => {
    const driver = create('request');

    const answer = driver.ask('approveFresh', said);
    expect(driver.way.held()).toBe(true);
    await answer;

    expect(driver.way.held()).toBe(false);
  });

  it.each<KcHouseAnswer>([{ status: 'signed-out' }, { status: 'ask', appName: 'Notes' }])('stays held after %o', async (said) => {
    const driver = create('request');

    await driver.ask('approveFresh', said);

    expect(driver.way.held()).toBe(true);
  });

  it.each([
    ['approve', 401],
    ['approve', 0],
    ['approveFresh', 401],
    ['approveFresh', 403],
    ['approveFresh', 0],
  ] as const)('rejects %s with the HTTP error %i as it came, headers included, and stays with the request', async (method, status) => {
    const driver = create('request');
    const first = driver.way.shown();

    const failure: unknown = await driver.fail(method, status, { 'X-Proof': 'needed' }).catch((error: unknown) => error);

    expect(failure).toBeInstanceOf(HttpErrorResponse);
    expect((failure as HttpErrorResponse).status).toBe(status);
    expect((failure as HttpErrorResponse).headers.get('X-Proof')).toBe('needed');
    expect(driver.way.shown()).toBe(first);
    expect(driver.way.held()).toBe(method === 'approveFresh');
  });

  it('takes the request away when it expires, after which nothing answers or leaves', async () => {
    const driver = create('request');
    const answer = await driver.ask('approve', { status: 'paused' });
    driver.way.hold();
    expect(driver.way.expired()).toBe(false);

    driver.expire();

    expect([driver.way.expired(), driver.way.held(), driver.way.shown()]).toEqual([true, false, null]);
    driver.way.leave(answer);
    expect(driver.left()).toBe(0);
    await expect(driver.way.approve()).rejects.toThrow();
    await expect(driver.way.approveFresh()).rejects.toThrow();
    await expect(driver.way.refuse()).rejects.toThrow();
    expect(driver.arrive()).toBe(true);
    expect(driver.way.expired()).toBe(false);
  });

  it.each(['done', 'refused'] as const)('never covers the final answer %s with expired', async (status) => {
    const driver = create('request');
    const first = driver.way.shown();
    const answer = await driver.ask('approve', status === 'done' ? DONE : { status, reason: 'restricted' as never });

    driver.expire();

    expect([driver.way.expired(), driver.way.shown()]).toEqual([false, first]);
    driver.way.leave(answer);
    expect(driver.left()).toBe(status === 'done' ? 1 : 0);
  });

  it('never covers the refusal of the owner with expired', async () => {
    const driver = create('request');
    await driver.refuse();

    driver.expire();

    expect(driver.way.expired()).toBe(false);
    driver.way.leave('refused');
    expect(driver.left()).toBe(1);
  });

  it('is unanswered again while a paused request is tried once more', async () => {
    const driver = create('request');
    await driver.ask('approve', { status: 'paused' });

    const again = driver.ask('approveFresh', { status: 'paused' });

    expect(driver.arrive()).toBe(false);
    await again;
  });

  it('is unanswered again while a paused request is refused', async () => {
    const driver = create('request');
    await driver.ask('approve', { status: 'paused' });

    const refusal = driver.refuse();

    expect(driver.arrive()).toBe(false);
    await refusal;
  });

  it('rejects the answer that comes after the request expired', async () => {
    const driver = create('request');

    const late = driver.ask('approve', DONE);
    driver.expire();

    await expect(late).rejects.toThrow();
  });
});
