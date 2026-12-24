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

  const create = async (returnOrigin: string | null = APP_ORIGIN, path = '/notes'): Promise<void> => {
    context = configureHouseReturn({ path });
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

  it('says where it leads, and on a click keeps the page and goes to the house with the request', async () => {
    await create();
    expect(text()).toContain('You will be taken to “Our house”.');
    expect(context.went).toEqual([]);

    await click();
    context.http.expectOne(START).flush({ attemptId: 'a', request: 'req~1', housePage: HOUSE_PAGE });
    await settle(fixture);

    expect(context.went).toEqual([`assign ${HOUSE_PAGE}#req~1`]);
    expect(globalThis.sessionStorage.getItem('kc-house-wanted')).toBe('/notes');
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
    [500, null, 'cannot be reached'],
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
