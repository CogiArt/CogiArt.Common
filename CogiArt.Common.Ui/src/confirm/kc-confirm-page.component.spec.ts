// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { textOf } from '../testing/dom.testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation } from '../testing/kc-translation.testing';
import { ThemeService } from '../theme';
import { kcHouseReturnTarget } from '../house-return/kc-house-wanted-page.helper';
import { kcConfirmAddress, kcConfirmIsReturnAddress } from './kc-confirm-address.helper';
import { KC_CONFIRM_SIGN_IN_HEIGHT, KC_CONFIRM_SIGN_IN_WAIT_MS } from './kc-confirm.constants';
import { KC_CONFIRM_SIGN_IN_PAGE } from './kc-confirm-sign-in-page.token';
import { KcConfirmPageComponent } from './kc-confirm-page.component';

const ITEM = '/api/common/confirm/draft-1';
const PREFERENCES = '/api/preferences';
const CONTENT = { title: 'Send the draft?', text: 'To: <b>Alex</b>\nHello', tag: 'TAG-1' };
const IN_WINDOW = '?id=request-1&ref=draft-1&window=1';

describe('KcConfirmPageComponent', () => {
  let fixture: ComponentFixture<KcConfirmPageComponent>;
  let http: HttpTestingController;
  let page: EventTarget;
  let focused: boolean;
  let visibility: DocumentVisibilityState;
  let closed: number;
  let signals: string[];

  const create = (search = '?ref=draft-1', { pathname = '/modal/confirm', top = null as unknown, stored = { theme: null, language: null } as { theme: string | null; language: string | null }, signInPage = null as string | null } = {}): void => {
    const view = Object.assign(new EventTarget(), { location: { search, pathname, assign: (path: string) => void signals.push(path) }, navigator: { language: 'en' }, localStorage, matchMedia: window.matchMedia?.bind(window), top, close: () => closed++ });
    view.top ??= view;
    page = view;
    const fakeDocument = new Proxy(document, {
      get: (target, property) => {
        if (property === 'defaultView') return view;
        if (property === 'visibilityState') return visibility;
        if (property === 'hasFocus') return () => focused;
        const value = Reflect.get(target, property) as unknown;
        return typeof value === 'function' ? value.bind(target) : value;
      },
    });
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig({}),
        kcTestTranslation(),
        { provide: DOCUMENT, useValue: fakeDocument },
        { provide: KC_CONFIRM_SIGN_IN_PAGE, useValue: signInPage },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcConfirmPageComponent);
    fixture.detectChanges();
    http.match(PREFERENCES).forEach((request) => request.flush(stored));
    fixture.detectChanges();
  };
  const show = (content = CONTENT): void => {
    http.expectOne({ method: 'GET', url: ITEM }).flush(content);
    fixture.detectChanges();
  };
  const wait = (milliseconds: number): void => {
    vi.advanceTimersByTime(milliseconds);
    fixture.detectChanges();
  };
  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const button = (name: string): HTMLButtonElement | null => element().querySelector<HTMLButtonElement>(`#kc-confirm-${name}`);
  const click = (name: string): void => {
    button(name)!.click();
    fixture.detectChanges();
  };
  const answerYes = (status: number): void => {
    http.expectOne({ method: 'POST', url: ITEM }).flush(null, { status, statusText: 'x' });
    fixture.detectChanges();
  };
  const refocus = (): void => {
    focused = false;
    page.dispatchEvent(new Event('blur'));
    focused = true;
    page.dispatchEvent(new Event('focus'));
    fixture.detectChanges();
  };

  beforeEach(() => {
    vi.useFakeTimers();
    focused = true;
    visibility = 'visible';
    closed = 0;
    signals = [];
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
    vi.useRealTimers();
  });

  it('shows title and text as plain text', () => {
    create();
    show();

    expect(textOf(element().querySelector('h1'))).toBe(CONTENT.title);
    expect(element().querySelector('.text')!.textContent).toBe(CONTENT.text);
    expect(element().querySelector('b')).toBeNull();
  });

  it('shows what is technical in a field of its own, closed, so that the text cannot pass for it', () => {
    create();
    show({ ...CONTENT, text: 'Hello\n\nDetails\n{"to":"Alex"}', details: 'Tool: send\n{"to":"<b>Sam</b>"}' } as typeof CONTENT);

    const details = element().querySelector('details')!;
    expect(details.open).toBe(false);
    expect(details.querySelector('.text')!.textContent).toBe('Tool: send\n{"to":"<b>Sam</b>"}');
    expect(element().querySelectorAll('details')).toHaveLength(1);
    expect(element().querySelector('.text')!.closest('details')).toBeNull();
    expect(element().querySelector('b')).toBeNull();
  });

  it('opens the details from the start where the app says so, and shows none without any', () => {
    create();
    show({ ...CONTENT, details: '{}', detailsOpen: true } as typeof CONTENT);
    expect(element().querySelector('details')!.open).toBe(true);

    TestBed.resetTestingModule();
    create();
    show();
    expect(element().querySelector('details')).toBeNull();
  });

  it('shows the stored theme and language, writes neither and tells the server the language of the page', () => {
    create('?ref=draft-1', { stored: { theme: 'light', language: 'fr' } });

    const asked = http.expectOne({ method: 'GET', url: ITEM });
    expect(asked.request.headers.get('X-Kc-Language')).toBe('fr');
    expect(TestBed.inject(ThemeService).theme()).toBe('light');
    asked.flush(CONTENT);
    wait(1000);
    click('yes');
    expect(http.expectOne({ method: 'POST', url: ITEM }).request.headers.get('X-Kc-Language')).toBe('fr');
  });

  it('takes a yes only after the page has been in front for a second', () => {
    create();
    show();

    wait(999);
    expect(button('yes')!.disabled).toBe(true);
    wait(1);
    expect(button('yes')!.disabled).toBe(false);
  });

  it('begins the second anew at every change of focus', () => {
    create();
    show();
    wait(900);
    refocus();
    wait(900);
    expect(button('yes')!.disabled).toBe(true);
    wait(100);
    expect(button('yes')!.disabled).toBe(false);

    refocus();
    expect(button('yes')!.disabled).toBe(true);
  });

  it('never takes a yes while the page is hidden or behind another window', () => {
    focused = false;
    create();
    show();
    wait(5000);
    expect(button('yes')!.disabled).toBe(true);

    focused = true;
    visibility = 'hidden';
    page.dispatchEvent(new Event('focus'));
    wait(5000);
    expect(button('yes')!.disabled).toBe(true);
  });

  it('takes no yes when the focus is gone at the click, though no event said so', () => {
    create();
    show();
    wait(1000);
    focused = false;

    click('yes');

    http.expectNone({ method: 'POST', url: ITEM });
  });

  it('sends the tag of what was shown and closes itself', () => {
    create();
    show();
    wait(1000);

    click('yes');

    const call = http.expectOne({ method: 'POST', url: ITEM });
    expect(call.request.body).toEqual({ tag: 'TAG-1' });
    call.flush(null, { status: 204, statusText: 'x' });
    fixture.detectChanges();
    expect(closed).toBe(1);
    expect(textOf(element())).toBe('confirm.done');
    expect(signals).toEqual([]);
  });

  it('shows other content anew and waits again', () => {
    create();
    show();
    wait(1000);
    click('yes');
    answerYes(409);
    show({ ...CONTENT, text: 'To: Kim', tag: 'TAG-2' });

    expect(textOf(element())).toContain('To: Kim');
    expect(textOf(element())).toContain('confirm.changed');
    expect(button('yes')!.disabled).toBe(true);
    wait(1000);
    click('yes');
    expect(http.expectOne({ method: 'POST', url: ITEM }).request.body).toEqual({ tag: 'TAG-2' });
  });

  it('only closes on cancel', () => {
    create();
    show();

    click('cancel');

    expect(closed).toBe(1);
    expect(textOf(element())).toBe('confirm.closed');
  });

  it.each([
    [401, 'confirm.signed-out'],
    [403, 'confirm.not-allowed'],
    [404, 'confirm.gone'],
    [500, 'confirm.failed'],
  ])('says a fixed text when the content answers %s', (status, key) => {
    create();
    http.expectOne(ITEM).flush(null, { status, statusText: 'x' });
    fixture.detectChanges();

    expect(textOf(element().querySelector('[role="status"]'))).toBe(key);
    expect(button('close')).not.toBeNull();
    expect(button('yes')).toBeNull();
  });

  const signedOut = (step: string): void => {
    if (step === 'content') http.expectOne(ITEM).flush(null, { status: 401, statusText: 'x' });
    else {
      show();
      wait(1000);
      click('yes');
      answerYes(401);
    }
    fixture.detectChanges();
  };
  const signIns = (): string[] => signals.filter((signal) => signal.startsWith('/login'));

  it.each(
    [
      ['?ref=draft-1&returnUrl=/other&page=https://elsewhere.example', '/modal/confirm?ref=draft-1&back=1'],
      ['?ref=draft-1&whole=1&returnUrl=//elsewhere.example', '/modal/confirm?ref=draft-1&whole=1&back=1'],
      [`${IN_WINDOW}&returnUrl=/other`, '/modal/confirm?id=request-1&ref=draft-1&window=1&back=1'],
    ].flatMap(([search, back]) => ['content', 'yes'].map((step) => [search, step, back])),
  )('goes from %s to the sign-in when the %s answers signed out, and names the same confirmation as the way back', (search, step, back) => {
    create(search, { signInPage: '/login' });
    signedOut(step);
    wait(KC_CONFIRM_SIGN_IN_WAIT_MS);

    expect(signIns()).toEqual([`/login?returnUrl=${encodeURIComponent(back)}`]);
    expect(kcHouseReturnTarget(new URL(signIns()[0], 'https://app.example'))).toBe(back);
    expect(kcConfirmIsReturnAddress(back)).toBe(true);
  });

  it.each([
    ['?ref=draft-1&back=1', '/login'],
    ['?ref=draft-1&whole=1&back=1', '/login'],
    [`${IN_WINDOW}&back=1`, '/login'],
    ['?ref=draft-1', null],
    ['?ref=draft-1&whole=1', null],
    [IN_WINDOW, null],
  ])('stays at the text when signed out at %s with the sign-in page %s', (search, signInPage) => {
    create(search, { signInPage });
    signedOut('content');
    wait(KC_CONFIRM_SIGN_IN_WAIT_MS);

    expect(signIns()).toEqual([]);
    expect(textOf(element().querySelector('[role="status"]'))).toBe('confirm.signed-out');
  });

  it('shows the confirmation again after the way back and takes a yes only after the second in front', () => {
    create(`${IN_WINDOW}&back=1`, { signInPage: '/login' });
    show();
    wait(999);
    expect(button('yes')!.disabled).toBe(true);
    wait(1);
    click('yes');
    const yes = http.expectOne({ method: 'POST', url: ITEM });
    expect(yes.request.body).toEqual({ tag: CONTENT.tag });
    yes.flush(null, { status: 204, statusText: 'x' });

    expect(signals).toEqual(['/__shell/confirm-end?id=request-1&status=done']);
  });

  it.each([
    ['?ref=draft-1', { top: {} }],
    [IN_WINDOW, { top: {} }],
    ['?ref=draft-1&whole=1', { top: {} }],
  ])('offers no sign-in inside a frame at %s', (search, place) => {
    create(search, { ...place, signInPage: '/login' });
    wait(KC_CONFIRM_SIGN_IN_WAIT_MS);

    expect(signals).toEqual([]);
    expect(textOf(element().querySelector('[role="status"]'))).toBe('confirm.gone');
  });

  it('gives the client window room for the sign-in before it goes there, and says nothing after that', () => {
    let measured = (): void => undefined;
    vi.stubGlobal('ResizeObserver', class {
      constructor(callback: () => void) {
        measured = callback;
      }
      observe(): void {
        measured();
      }
      disconnect(): void {
        measured = () => undefined;
      }
    });
    const height = vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockReturnValue({ height: 90 } as DOMRect);
    onTestFinished(() => {
      height.mockRestore();
      vi.unstubAllGlobals();
    });
    create(IN_WINDOW, { signInPage: '/login' });
    TestBed.tick();
    measured();
    signedOut('content');
    height.mockReturnValue({ height: 120 } as DOMRect);
    measured();

    expect(signals).toEqual([
      '/__shell/confirm-height?id=request-1&px=90',
      `/__shell/confirm-height?id=request-1&px=${KC_CONFIRM_SIGN_IN_HEIGHT}`,
    ]);
    wait(KC_CONFIRM_SIGN_IN_WAIT_MS);
    height.mockReturnValue({ height: 130 } as DOMRect);
    measured();

    expect(signals.slice(2)).toEqual([`/login?returnUrl=${encodeURIComponent('/modal/confirm?id=request-1&ref=draft-1&window=1&back=1')}`]);
  });

  it('goes to no sign-in once the person closes the client window', () => {
    create(IN_WINDOW, { signInPage: '/login' });
    signedOut('content');
    click('close');
    wait(KC_CONFIRM_SIGN_IN_WAIT_MS);

    expect(signIns()).toEqual([]);
    expect(signals.at(-1)).toBe('/__shell/confirm-end?id=request-1&status=cancelled');
  });

  describe('with a head of its own', () => {
    const HEADED = `${IN_WINDOW}&head=1`;
    const escape = (): void => {
      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      fixture.detectChanges();
    };
    const cancelled = '/__shell/confirm-end?id=request-1&status=cancelled';

    it('has title and cross while loading, with the content and after the end', () => {
      create(HEADED);
      expect(textOf(element().querySelector('h1'))).toBe('confirm.title');
      expect(button('x')!.disabled).toBe(false);

      show();
      expect(element().querySelectorAll('h1')).toHaveLength(1);
      expect(textOf(element().querySelector('h1'))).toBe(CONTENT.title);
      click('x');

      expect(button('x')).not.toBeNull();
      expect(signals).toEqual([cancelled]);
      click('x');
      expect(signals).toEqual([cancelled]);
    });

    it('closes on Escape as on the cross, and not without the head', () => {
      create(HEADED);
      show();
      escape();

      expect(signals).toEqual([cancelled]);
    });

    it('keeps the page without head=1 as it was', () => {
      create(IN_WINDOW);
      show();
      escape();

      expect(button('x')).toBeNull();
      expect(signals).toEqual([]);
    });

    it('keeps closing off while the yes is on its way and claims nothing when closed after ten seconds', () => {
      create(HEADED);
      show();
      wait(1000);
      click('yes');
      escape();
      expect(button('x')!.disabled).toBe(true);
      expect(button('cancel')!.disabled).toBe(true);
      wait(10_000);
      click('x');

      expect(textOf(element().querySelector('[role="status"]'))).toBe('confirm.unsure');
      expect(signals).toEqual([cancelled]);
      http.expectOne({ method: 'POST', url: ITEM }).flush(null, { status: 204, statusText: 'x' });
      expect(signals).toEqual([cancelled]);
    });

    it('says it could not load when the content takes too long', () => {
      create(HEADED);
      wait(10_000);

      expect(textOf(element().querySelector('[role="status"]'))).toBe('confirm.failed');
      expect(http.expectOne(ITEM).cancelled).toBe(true);
    });

    it('carries head=1 on every height and on the way back from the sign-in', () => {
      vi.stubGlobal('ResizeObserver', class {
        observe(): void {}
        disconnect(): void {}
      });
      const height = vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockReturnValue({ height: 90 } as DOMRect);
      onTestFinished(() => {
        height.mockRestore();
        vi.unstubAllGlobals();
      });
      create(HEADED, { signInPage: '/login' });
      TestBed.tick();
      signedOut('content');
      wait(KC_CONFIRM_SIGN_IN_WAIT_MS);
      const back = '/modal/confirm?id=request-1&ref=draft-1&window=1&head=1&back=1';

      expect(signals).toEqual([
        '/__shell/confirm-height?id=request-1&px=90&head=1',
        `/__shell/confirm-height?id=request-1&px=${KC_CONFIRM_SIGN_IN_HEIGHT}&head=1`,
        `/login?returnUrl=${encodeURIComponent(back)}`,
      ]);
      expect(kcConfirmIsReturnAddress(back)).toBe(true);
    });

    it.each(['head=2', 'head=1&head=1', 'head=', 'head=true'])('brings no head for %s', (head) => {
      create(`${IN_WINDOW}&${head}`);
      show();

      expect(button('x')).toBeNull();
    });

    it.each([
      '/modal/confirm?id=b&ref=a&window=1&head=2&back=1',
      '/modal/confirm?id=b&ref=a&window=1&head=1&head=1&back=1',
      '/modal/confirm?id=b&ref=a&head=1&window=1&back=1',
      '/modal/confirm?ref=a&head=1&back=1',
      '/modal/confirm?ref=a&whole=1&head=1&back=1',
    ])('takes "%s" for no way back', (address) => {
      expect(kcConfirmIsReturnAddress(address)).toBe(false);
    });
  });

  it.each([
    'https://elsewhere.example/modal/confirm?ref=a&back=1',
    '//elsewhere.example/modal/confirm?ref=a&back=1',
    '/modal/confirm',
    '/modal/confirm?ref=a',
    '/modal/confirm?ref=a&whole=1',
    '/modal/confirm?ref=a&back=1&returnUrl=/x',
    '/modal/confirm?ref=a&back=1#x',
    '/modal/confirm?ref=a.b&back=1',
    '/modal/confirm?ref=a&ref=b&back=1',
    '/modal/confirm?ref=a&window=1&back=1',
    '/modal/confirm?id=b&ref=a&whole=1&back=1',
    '/modal/confirm;x=1?ref=a&back=1',
    '/modal/other?ref=a&back=1',
    '/Modal/Confirm?ref=a&back=1',
    `/modal/confirm?ref=${'a'.repeat(129)}&back=1`,
    '',
  ])('takes "%s" for no way back', (address) => {
    expect(kcConfirmIsReturnAddress(address)).toBe(false);
  });

  it.each([
    [401, 'confirm.signed-out'],
    [403, 'confirm.not-allowed'],
    [404, 'confirm.gone'],
    [500, 'confirm.unsure'],
  ])('says a fixed text when the yes answers %s', (status, key) => {
    create();
    show();
    wait(1000);
    click('yes');
    answerYes(status);

    expect(textOf(element().querySelector('[role="status"]'))).toBe(key);
    expect(button('close')).not.toBeNull();
    expect(closed).toBe(0);
  });

  it.each(['', '?ref=', '?ref=a.b', '?ref=../x', '?ref=a&ref=b', `?ref=${'a'.repeat(129)}`])('asks the server nothing for the address "%s"', (search) => {
    create(search);

    expect(textOf(element().querySelector('[role="status"]'))).toBe('confirm.gone');
  });

  it.each([{ top: {} }, { pathname: '/modal;x=1/confirm' }, { pathname: '//modal/confirm' }])('works only at its own address as the top page: %o', (place) => {
    create('?ref=draft-1', place);

    expect(textOf(element().querySelector('[role="status"]'))).toBe('confirm.gone');
    expect(button('yes')).toBeNull();
  });

  it('takes a window without a proper request for one of the browser', () => {
    create('?id=a.b&ref=draft-1&window=1');
    show();
    click('cancel');

    expect(closed).toBe(1);
    expect(signals).toEqual([]);
  });

  it.each([
    ['yes', 'done'],
    ['cancel', 'cancelled'],
  ])('tells the client the end after %s by the address alone and leaves the closing to it', (name, status) => {
    create(IN_WINDOW);
    show();
    wait(1000);
    click(name);
    if (name === 'yes') answerYes(204);

    expect(signals).toEqual([`/__shell/confirm-end?id=request-1&status=${status}`]);
    expect(closed).toBe(0);
  });

  it('tells the client shell its height once per change', () => {
    let measured = (): void => undefined;
    vi.stubGlobal('ResizeObserver', class {
      constructor(callback: () => void) {
        measured = callback;
      }
      observe(): void {
        measured();
      }
      disconnect(): void {
        measured = () => undefined;
      }
    });
    const height = vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockReturnValue({ height: 240.2 } as DOMRect);
    create(IN_WINDOW);
    TestBed.tick();
    measured();
    height.mockReturnValue({ height: 300 } as DOMRect);
    measured();
    show();

    expect(signals).toEqual(['/__shell/confirm-height?id=request-1&px=241', '/__shell/confirm-height?id=request-1&px=300']);
    height.mockRestore();
    vi.unstubAllGlobals();
  });

  it('takes the request of the client only with window=1 and a proper id', () => {
    const read = (search: string): unknown => {
      const view = { location: { search, pathname: '/modal/confirm' }, top: null as unknown };
      view.top = view;
      return kcConfirmAddress(view as unknown as Window);
    };

    expect(read(IN_WINDOW)).toEqual({ ref: 'draft-1', windowId: 'request-1', ownHead: false });
    expect(read('?id=request-1&ref=draft-1&head=1')).toEqual({ ref: 'draft-1', windowId: null, ownHead: false });
    expect(read('?id=a%26status%3Ddone&ref=draft-1&window=1')).toEqual({ ref: 'draft-1', windowId: null, ownHead: false });
  });
});
