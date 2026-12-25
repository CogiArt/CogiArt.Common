// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf } from '../testing/dom.testing';
import { APP_ORIGIN, configureHouseReturn, HOUSE_PAGE, HouseReturnContext } from './house-return.testing';
import { KcHouseSignInComponent } from './kc-house-sign-in.component';

const SOURCE = '/api/app-link/sign-in/source';
const START = '/api/app-link/sign-in/start';

describe('KcHouseSignInComponent', () => {
  let context: HouseReturnContext;
  let fixture: ComponentFixture<KcHouseSignInComponent>;

  const create = async (returnOrigin: string | null = APP_ORIGIN, path = '/notes', search = ''): Promise<void> => {
    context = configureHouseReturn({ path, search });
    fixture = TestBed.createComponent(KcHouseSignInComponent);
    fixture.detectChanges();
    context.http.expectOne(SOURCE).flush({ name: 'Our house', returnOrigin });
    await settle(fixture);
  };
  const text = (): string => textOf(fixture.nativeElement as Element);
  const click = async (): Promise<void> => {
    (fixture.nativeElement as Element).querySelector<HTMLButtonElement>('#kc-house-sign-in')!.click();
    await settle(fixture);
  };

  beforeEach(() => globalThis.sessionStorage.clear());
  afterEach(() => {
    context.http.verify();
    globalThis.sessionStorage.clear();
    TestBed.resetTestingModule();
  });

  it('says where it leads, and on a click goes to the house with the request', async () => {
    await create();
    expect(text()).toContain('You sign in for your connected apps in one place: at “Our house”. One click takes you there.');
    expect(text()).toContain('If you are already signed in there, you do not need a password.');
    expect(context.went).toEqual([]);

    await click();
    context.http.expectOne(START).flush({ attemptId: 'a', request: 'req~1', housePage: HOUSE_PAGE });
    await settle(fixture);

    expect(context.went).toEqual([`assign ${HOUSE_PAGE}#req~1`]);
    expect(globalThis.sessionStorage.length).toBe(0);
  });

  it('claims no name and no connected apps while the house gave no name', async () => {
    context = configureHouseReturn({ path: '/notes', search: '' });
    fixture = TestBed.createComponent(KcHouseSignInComponent);
    fixture.detectChanges();
    context.http.expectOne(SOURCE).flush({ name: null, returnOrigin: APP_ORIGIN });
    await settle(fixture);
    expect(text()).toContain('This app has no password of its own. You sign in at one place that several CogiArt apps can share.');

    await click();
    context.http.expectOne(START).flush({ reason: 'not-linked' }, { status: 409, statusText: 'x' });
    await settle(fixture);

    expect(text()).toContain('This app is not connected to the shared sign-in yet.');
    expect(text()).not.toContain('“');
  });

  it.each([
    ['/login', '?returnUrl=%2Fnotes%3Fopen%3D1', '/notes?open=1'],
    ['/notes', '?open=1&token=x', '/'],
    ['/login', '', '/'],
    ['/login', '?returnUrl=%2F%2Fother.example', '/'],
    ['/login', '?returnUrl=%2Ffrom-house', '/'],
  ])('keeps only the return target the app already knows, on %s%s: %s', async (path, search, wanted) => {
    await create(APP_ORIGIN, path, search);

    await click();
    context.http.expectOne(START).flush({ attemptId: 'a', request: 'req~1', housePage: HOUSE_PAGE });

    expect(globalThis.sessionStorage.getItem('kc-house-wanted') ?? '/').toBe(wanted);
  });

  it('takes the return target along when it moves to the host name the house knows', async () => {
    await create('http://localhost:5100', '/login', '?returnUrl=%2Fnotes&other=1');

    await click();

    expect(context.went).toEqual(['assign http://localhost:5100/login?returnUrl=%2Fnotes']);
  });

  it('keeps nothing after a start that failed', async () => {
    await create(APP_ORIGIN, '/login', '?returnUrl=%2Fnotes');

    await click();
    context.http.expectOne(START).flush(null, { status: 500, statusText: 'x' });
    await settle(fixture);

    expect(globalThis.sessionStorage.length).toBe(0);
  });

  it('frees the button only once the house is known, and loads that again after a failure', async () => {
    context = configureHouseReturn({ path: '/notes' });
    fixture = TestBed.createComponent(KcHouseSignInComponent);
    fixture.detectChanges();
    const button = (): HTMLButtonElement | null => (fixture.nativeElement as Element).querySelector('#kc-house-sign-in');
    expect(button()?.disabled).toBe(true);

    context.http.expectOne(SOURCE).flush(null, { status: 500, statusText: 'x' });
    await settle(fixture);
    expect(button()?.disabled).toBe(true);
    expect(text()).toContain('cannot be reached');

    (fixture.nativeElement as Element).querySelector<HTMLButtonElement>('#kc-house-reload')!.click();
    context.http.expectOne(SOURCE).flush({ name: 'Our house', returnOrigin: null });
    await settle(fixture);

    expect(button()?.disabled).toBe(false);
    expect(text()).not.toContain('cannot be reached');
  });

  it('neither starts nor moves inside the client shell', async () => {
    context = configureHouseReturn({ path: '/notes', shell: true });
    fixture = TestBed.createComponent(KcHouseSignInComponent);
    fixture.detectChanges();
    context.http.expectOne(SOURCE).flush({ name: 'Our house', returnOrigin: 'http://localhost:5100' });
    await settle(fixture);

    await click();

    context.http.expectNone(START);
    expect(context.went).toEqual([]);
  });

  it('only moves to the host name the house knows before it starts', async () => {
    await create('http://localhost:5100');

    await click();

    expect(context.went).toEqual(['assign http://localhost:5100/notes']);
    context.http.expectNone(START);
  });

  it.each<[number, object | null, string]>([
    [409, { reason: 'not-linked' }, 'not connected'],
    [409, { reason: 'no-right' }, 'switched off'],
    [409, { reason: 'sign-out-pending' }, 'sign-out is still on its way'],
    [409, { reason: 'link-ended' }, 'was ended'],
    [409, { reason: 'too-many' }, 'Too many'],
    [429, null, 'Too many'],
    [502, null, 'cannot be reached'],
    [500, null, 'no longer valid'],
  ])('stays and says why a start failed: %i %o', async (status, body, expected) => {
    await create();

    await click();
    context.http.expectOne(START).flush(body, { status, statusText: 'x' });
    await settle(fixture);

    expect(text()).toContain(expected);
    expect(context.went).toEqual([]);
  });

  it.each([undefined, 'http://other.example/allow', `${HOUSE_PAGE}/x`])('goes nowhere for the house page %s', async (housePage) => {
    await create();

    await click();
    context.http.expectOne(START).flush({ attemptId: 'a', request: 'req~1', housePage });
    await settle(fixture);

    expect(context.went).toEqual([]);
    expect(text()).toContain('cannot be reached');
  });
});
