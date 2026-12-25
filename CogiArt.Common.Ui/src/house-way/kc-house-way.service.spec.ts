// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { KC_SHELL_MARKER } from '../core/shell/kc-shell.constants';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { KcHouseAnswer } from './kc-house-answer.type';
import { parseKcHouseOrigin } from './kc-house-origin.helper';
import { KcHouseWayService } from './kc-house-way.service';

const ATTEMPT = 'b'.repeat(32);
const request = (kind: string, attempt = ATTEMPT): string => `cogiart-signin1.${'a'.repeat(32)}.${attempt}.${'c'.repeat(64)}.${kind}`;
const RELEASE = 'Rel_ease-'.padEnd(43, 'v');
const BACK = 'https://app.example/from-house';
const APPROVE = '/api/app-link/sign-in/approve';
const DONE: KcHouseAnswer = { status: 'done', release: RELEASE, returnAddress: BACK };

import { KC_OWN_PROOF_ACTION } from '../auth/own-proof/kc-own-proof-action.token';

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
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: '**', children: [] }]),
        kcTestConfig({}),
        { provide: DOCUMENT, useValue: fake },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(KcHouseWayService);
  };
  const taken = (kind = 'open'): KcHouseWayService => {
    const way = create(`#${request(kind)}`);
    way.takeFromAddress();
    return way;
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

  it('takes no request from the address inside the client shell, and removes it there too', () => {
    const way = create(`#${request('open')}`, true);

    expect(way.takeFromAddress()).toBe(false);
    expect(way.shown()).toBeNull();
    expect(steps).toEqual(['clean https://house.example/allow']);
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

  it('rejects failures without the request in them', async () => {
    const way = taken('fresh');

    const cancelled = way.approveFresh();
    const asked = http.expectOne(`${APPROVE}-fresh`);
    expect(asked.request.context.get(KC_OWN_PROOF_ACTION)?.text).toBe('auth.proof.action.app-fresh');
    asked.flush(null, { status: 403, statusText: 'x' });
    await expect(cancelled).rejects.toBeDefined();
    expect(way.held()).toBe(true);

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

  it('shows no request any more once it has left with the answer', async () => {
    const way = taken();
    const answer = way.approve();
    http.expectOne(APPROVE).flush(DONE);

    way.leave(await answer);

    expect(way.shown()).toBeNull();
    expect(way.expired()).toBe(false);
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
