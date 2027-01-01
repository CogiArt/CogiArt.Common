// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { HttpBackend, HttpClient, HttpResponse, provideHttpClient } from '@angular/common/http';
import { NgZone, provideZoneChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { fakeShell, FakeShell } from '../../testing/fake-shell.testing';
import { typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { KcShellBridgeService } from '../shell/kc-shell-bridge.service';
import { KcUnsavedInputService } from '../unsaved-input/kc-unsaved-input.service';
import { KcPageHoldService } from './kc-page-hold.service';
import { KC_PAGE_UPDATE_INTERVAL_MS, KC_PAGE_UPDATE_QUIET_MS } from './kc-page-update.constants';
import { KcPageUpdateService } from './kc-page-update.service';

const OLD = 'main-AAAA1111.js';
const NEW = 'main-BBBB2222.js';
const index = (script: string): string => `<!doctype html><script src="polyfills-X.js" type="module"></script><script src="${script}" type="module"></script>`;

describe('KcPageUpdateService', () => {
  const origin = new URL(document.baseURI).origin;
  let shell: FakeShell;
  let events: EventTarget;
  let reload: ReturnType<typeof vi.fn>;
  let fetch: ReturnType<typeof vi.fn>;
  let stored: Map<string, string>;
  let visibility: DocumentVisibilityState;
  let served: string;
  let backend: Subject<HttpResponse<unknown>>;
  let added: Element[];

  const show = (html: string): void => {
    const holder = document.createElement('div');
    holder.innerHTML = html;
    document.body.appendChild(holder);
    added.push(holder);
  };
  const settle = async (): Promise<void> => {
    await vi.advanceTimersByTimeAsync(0);
  };
  const focus = async (): Promise<void> => {
    await settle();
    events.dispatchEvent(new Event('focus'));
    await settle();
  };
  const answer = (url: string, body: string, ok = true) => ({ ok, url, text: () => Promise.resolve(body) });

  const setup = (loaded: string | null = OLD) => {
    if (loaded !== null) {
      const script = document.createElement('script');
      script.setAttribute('src', loaded);
      script.setAttribute('type', 'text/plain');
      document.head.appendChild(script);
      added.push(script);
    }
    const view = Object.assign(shell.view, {
      addEventListener: events.addEventListener.bind(events),
      removeEventListener: events.removeEventListener.bind(events),
      location: { origin, href: document.baseURI, pathname: '/bar', reload, assign: () => undefined },
      fetch,
      DOMParser: window.DOMParser,
      sessionStorage: { getItem: (key: string) => stored.get(key) ?? null, setItem: (key: string, value: string) => stored.set(key, value) },
    });
    const page = new Proxy(document, {
      get: (target, property) => {
        if (property === 'defaultView') return view;
        const value = Reflect.get(target, property) as unknown;
        return typeof value === 'function' ? value.bind(target) : value;
      },
    });
    TestBed.configureTestingModule({
      providers: [provideZoneChangeDetection(), kcTestConfig(), provideHttpClient(), { provide: HttpBackend, useValue: { handle: () => backend } }, { provide: DOCUMENT, useValue: page }],
    });
    const service = TestBed.inject(KcPageUpdateService);
    if (loaded === null) service.start();
  };

  beforeEach(() => {
    vi.useFakeTimers();
    shell = fakeShell();
    events = new EventTarget();
    reload = vi.fn();
    served = NEW;
    backend = new Subject();
    stored = new Map();
    added = [];
    visibility = 'visible';
    fetch = vi.fn((url: string) => Promise.resolve(answer(url, index(served))));
    vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
    added.forEach((element) => element.remove());
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it('keeps a page whose main script has the same name', async () => {
    served = OLD;
    setup();
    await focus();

    expect(fetch).toHaveBeenCalledExactlyOnceWith(document.baseURI, { cache: 'no-cache' });
    expect(reload).not.toHaveBeenCalled();
  });

  it('is started by the common provider and loads the page again when the main script has another name', async () => {
    setup();
    await focus();

    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('looks when the page is shown and every five minutes while shown, never while hidden', async () => {
    served = OLD;
    setup();
    document.dispatchEvent(new Event('visibilitychange'));
    await settle();
    expect(fetch).toHaveBeenCalledTimes(1);

    await vi.advanceTimersByTimeAsync(KC_PAGE_UPDATE_INTERVAL_MS);
    expect(fetch).toHaveBeenCalledTimes(2);

    visibility = 'hidden';
    await vi.advanceTimersByTimeAsync(KC_PAGE_UPDATE_INTERVAL_MS);
    await focus();
    expect(fetch).toHaveBeenCalledTimes(2);
  });

  it.each([
    ['a typed text', '<input value="">', (root: ParentNode) => typeInto(root.querySelector('input')!, 'draft')],
    ['a typed area', '<textarea></textarea>', (root: ParentNode) => typeInto(root.querySelector('textarea')!, 'draft')],
    ['a changed form field', '<input type="checkbox" class="ng-dirty">', () => undefined],
    ['an editable text', '<div contenteditable="true">draft</div>', () => undefined],
    ['an open dialog', '<div role="dialog">Sure?</div>', () => undefined],
    ['blocks in the bar', '<ol kcBarSegments><li>block</li></ol>', () => undefined],
  ])('waits while the page shows %s and loads at the next occasion', async (_name, html, fill) => {
    show(html);
    setup();
    fill(added[0]);
    await focus();
    expect(reload).not.toHaveBeenCalled();

    added.forEach((element) => element.tagName === 'DIV' && element.remove());
    await focus();

    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('is not held by a field a form filled, a read-only one or a closed dialog', async () => {
    show('<input class="ng-pristine" id="bound"><input id="stored"><input readonly id="shown"><div hidden><div role="dialog">x</div></div>');
    added[0].querySelectorAll('input').forEach((input) => (input.value = 'from the server'));
    setup();
    await focus();

    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('waits while something is held, such as a recording or an answer', async () => {
    setup();
    const release = TestBed.inject(KcPageHoldService).hold(() => true);
    await focus();
    expect(reload).not.toHaveBeenCalled();

    release();
    await focus();
    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('waits while a card reports unsaved input', async () => {
    setup();
    TestBed.inject(KcUnsavedInputService).register({ input: () => true });
    await focus();

    expect(reload).not.toHaveBeenCalled();
  });

  it('waits while a request is pending, also in an app that keeps a timer running', async () => {
    setup();
    const timer = TestBed.inject(NgZone).run(() => setInterval(() => undefined, 1000));

    TestBed.inject(HttpClient).get('/api/slow').subscribe();
    await focus();
    expect(reload).not.toHaveBeenCalled();

    backend.next(new HttpResponse({ body: {} }));
    backend.complete();
    await focus();
    expect(reload).toHaveBeenCalledTimes(1);
    clearInterval(timer);
  });

  it('does not stay held after a request that failed or was given up', async () => {
    setup();
    const http = TestBed.inject(HttpClient);
    http.get('/api/given-up').subscribe().unsubscribe();
    http.get('/api/failing').subscribe({ error: () => undefined });
    backend.error(new Error('refused'));
    await focus();

    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('waits a moment after a message of the client shell', async () => {
    setup();
    TestBed.inject(KcShellBridgeService).start();
    shell.post({ kc: 2, type: 'handover-commit', id: 'a' });
    await focus();
    expect(reload).not.toHaveBeenCalled();

    await vi.advanceTimersByTimeAsync(KC_PAGE_UPDATE_QUIET_MS);
    await focus();
    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('loads a found version only once by itself', async () => {
    setup();
    await focus();
    await focus();
    await vi.advanceTimersByTimeAsync(KC_PAGE_UPDATE_INTERVAL_MS);
    expect(reload).toHaveBeenCalledTimes(1);

    served = 'main-CCCC3333.js';
    await focus();
    served = NEW;
    await focus();
    expect(reload).toHaveBeenCalledTimes(2);
  });

  it('does not load when it cannot remember that it did', async () => {
    setup();
    Object.assign(shell.view, { sessionStorage: { getItem: () => null, setItem: () => { throw new Error('full'); } } });
    await focus();

    expect(reload).not.toHaveBeenCalled();
  });

  it.each([
    ['no answer', () => Promise.reject(new TypeError('offline'))],
    ['an error page', (url: string) => Promise.resolve(answer(url, index(NEW), false))],
    ['a page without a main script', (url: string) => Promise.resolve(answer(url, '<p>maintenance</p>'))],
    ['a page of another origin', () => Promise.resolve(answer('https://elsewhere.example.com/', index(NEW)))],
    ['a new script that does not answer', (url: string) => Promise.resolve(answer(url, index(NEW), !url.endsWith('.js')))],
  ])('says nothing and stays after %s', async (_name, respond) => {
    fetch.mockImplementation(respond);
    setup();
    await focus();

    expect(reload).not.toHaveBeenCalled();
    expect(stored.size).toBe(0);
  });

  it('does nothing at all in a page without a main script', async () => {
    setup(null);
    await focus();
    await vi.advanceTimersByTimeAsync(KC_PAGE_UPDATE_INTERVAL_MS);

    expect(fetch).not.toHaveBeenCalled();
  });
});
