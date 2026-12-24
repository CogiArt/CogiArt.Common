// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_SHELL_MARKER } from '../core/shell/kc-shell.constants';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { KcHouseAnswer } from './kc-house-answer.type';
import { parseKcHouseOrigin } from './kc-house-origin.helper';
import { KcHouseWayService } from './kc-house-way.service';

const ATTEMPT = 'b'.repeat(32);
const request = (kind: string, attempt = ATTEMPT): string => `cogiart-signin1.${'a'.repeat(32)}.${attempt}.${'c'.repeat(64)}.${kind}`;
const RELEASE = 'Rel_ease-value';
const BACK = 'https://app.example/from-house';
const APPROVE = '/api/app-link/sign-in/approve';
const DONE: KcHouseAnswer = { status: 'done', release: RELEASE, returnAddress: BACK };

describe('KcHouseWayService', () => {
  let steps: string[];
  let location: { hash: string; href: string; replace: (url: string) => void };
  let http: HttpTestingController;

  const create = (hash: string, shell = false): KcHouseWayService => {
    steps = [];
    location = { hash, href: `https://house.example/allow${hash}`, replace: (url) => steps.push(`leave ${url}`) };
    const history = { state: null, replaceState: (_state: unknown, _title: string, url: string) => steps.push(`clean ${url}`) };
    const view = { location, history, ...(shell ? { [KC_SHELL_MARKER]: { contract: 2 } } : {}) };
    const fake = new Proxy(document, {
      get: (target, property) => {
        if (property === 'defaultView') return view;
        const value = Reflect.get(target, property) as unknown;
        return typeof value === 'function' ? value.bind(target) : value;
      },
    });
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({}), { provide: DOCUMENT, useValue: fake }],
    });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(KcHouseWayService);
  };
  const taken = (kind = 'open'): KcHouseWayService => {
    const way = create(`#${request(kind)}`);
    way.takeFromAddress();
    return way;
  };
  const another = (way: KcHouseWayService): void => {
    location.hash = `#${request('open', 'd'.repeat(32))}`;
    way.takeFromAddress();
  };

  afterEach(() => http.verify());

  it.each(['open', 'fresh'])('takes a request of kind %s and removes it from the address before any call', (kind) => {
    const way = create(`#${request(kind)}`);

    expect(way.takeFromAddress()).toBe(true);
    expect(steps).toEqual(['clean https://house.example/allow']);
    expect(way.shown()).toEqual({ ask: { request: request(kind), way: 'browser' }, kind });
  });

  it.each(['#other', `#${request('confirm')}`, `#${request('open')}.x`])('removes %s, takes nothing and calls nothing', async (hash) => {
    const way = create(hash);

    expect(way.takeFromAddress()).toBe(false);
    expect(steps).toEqual(['clean https://house.example/allow']);
    expect(way.shown()).toBeNull();
    await expect(way.approve()).rejects.toThrow();
  });

  it('does not read the address inside the client shell', () => {
    const way = create(`#${request('open')}`, true);

    expect(way.takeFromAddress()).toBe(false);
    expect(steps).toEqual([]);
  });

  it.each([
    ['approve', 'approve'],
    ['approveFresh', 'approve-fresh'],
  ] as const)('%s posts the request and answers what the house says', async (method, route) => {
    const way = taken();

    const answer = way[method]();
    const sent = http.expectOne(`/api/app-link/sign-in/${route}`);
    expect(sent.request.body).toEqual({ request: request('open'), way: 'browser' });
    sent.flush(DONE);

    await expect(answer).resolves.toEqual(DONE);
  });

  it('answers signed-out for a 401 and rejects other failures without the request in them', async () => {
    const way = taken('fresh');

    const signedOut = way.approveFresh();
    http.expectOne(`${APPROVE}-fresh`).flush(null, { status: 401, statusText: 'x' });
    await expect(signedOut).resolves.toEqual({ status: 'signed-out' });

    const failed = way.approve().catch((error: unknown) => JSON.stringify(error));
    http.expectOne(APPROVE).flush(null, { status: 500, statusText: 'x' });
    await expect(failed).resolves.not.toContain(request('fresh'));
  });

  it.each([
    [DONE, `#kc1=${ATTEMPT}.${RELEASE}`],
    [{ ...DONE, restricted: true } as KcHouseAnswer, `#kc1=${ATTEMPT}.${RELEASE}.restricted`],
  ])('leaves with replace to the return address', async (said, fragment) => {
    const way = taken();
    const answer = way.approve();
    http.expectOne(APPROVE).flush(said);

    way.leave(await answer);

    expect(steps).toEqual(['clean https://house.example/allow', `leave ${BACK}${fragment}`]);
  });

  it('leaves as refused to the address the refusal named', async () => {
    const way = taken('fresh');

    const refused = way.refuse();
    http.expectOne('/api/app-link/sign-in/refuse').flush({ returnAddress: BACK });
    await refused;
    way.leave('refused');

    expect(steps.at(-1)).toBe(`leave ${BACK}#kc1=${ATTEMPT}.refused`);
  });

  it.each([null, 'javascript:alert(1)//from-house', 'http://app.example/from-house', 'https://app.example/other'])(
    'stays for the return address %s',
    async (returnAddress) => {
      const way = taken();
      const answer = way.approve();
      http.expectOne(APPROVE).flush({ ...DONE, returnAddress });

      way.leave(await answer);

      expect(steps).toEqual(['clean https://house.example/allow']);
    },
  );

  it('never sends the answer of one request on the way of another', async () => {
    const way = taken();
    const early = way.approve();
    http.expectOne(APPROVE).flush(DONE);
    const answer = await early;
    const late = way.approve();
    another(way);
    http.expectOne(APPROVE).flush(DONE);

    await expect(late).rejects.toThrow();
    way.leave(answer);
    way.leave('refused');
    way.leave(DONE);

    expect(steps).toEqual(['clean https://house.example/allow', 'clean https://house.example/allow']);
  });

  it.each(['hold', 'approveFresh', 'refuse'] as const)('is held after %s, and no further request replaces it', (method) => {
    const way = taken();
    expect(way.held()).toBe(false);

    void way[method]();
    http.match(() => true);
    expect(way.held()).toBe(true);
    const first = way.shown();
    another(way);

    expect(way.shown()).toBe(first);
    expect(way.held()).toBe(true);
    expect(location.hash).toContain('d'.repeat(32));
    expect(steps).toEqual(['clean https://house.example/allow', 'clean https://house.example/allow']);
  });

  it('never puts a release of another form into the address', async () => {
    const way = taken();
    const answer = way.approve();
    http.expectOne(APPROVE).flush({ ...DONE, release: 'a b#c' });

    way.leave(await answer);

    expect(steps).toEqual(['clean https://house.example/allow']);
  });

  it('is not held by the approve that passes by itself', () => {
    const way = taken();

    void way.approve();
    http.expectOne(APPROVE);

    expect(way.held()).toBe(false);
  });

  it('keeps request and release out of storage and log', async () => {
    const logs = (['log', 'info', 'warn', 'error', 'debug'] as const).map((level) => vi.spyOn(console, level));
    const stored = vi.spyOn(Storage.prototype, 'setItem');
    const way = taken();
    const answer = way.approve();
    http.expectOne(APPROVE).flush(DONE);
    way.leave(await answer);

    expect(stored).not.toHaveBeenCalled();
    for (const log of logs) expect(log).not.toHaveBeenCalled();
    vi.restoreAllMocks();
  });
});

describe('parseKcHouseOrigin', () => {
  it.each(['https://app.example', 'https://app.example:8443', 'http://127.0.0.1:5000', 'http://[::1]:5000', 'http://localhost'])('takes %s', (origin) => {
    expect(parseKcHouseOrigin(origin)).toBe(origin);
  });

  it.each(['http://app.example', 'https://App.example', 'https://app.example/', 'https://app.example:443', 'https://u@app.example', 'ftp://localhost', 'null', 7, undefined])(
    'refuses %s',
    (origin) => {
      expect(parseKcHouseOrigin(origin)).toBeNull();
    },
  );
});
