// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { settle, textOf } from '../testing/dom.testing';
import { configureHouseReturn, HouseReturnContext } from './house-return.testing';
import { KcHouseReturnComponent } from './kc-house-return.component';

const VALUE = 'E'.repeat(43);
const ONCE = '/api/app-link/sign-in/once';
const SESSION = '/api/session';
const ABOUT = 'for at most four hours and with limits';
const INVALID = 'This emergency link is no longer valid';
const FAILED = 'That did not work just now';

describe('KcHouseReturnComponent with an emergency link', () => {
  let context: HouseReturnContext;
  let fixture: ComponentFixture<KcHouseReturnComponent>;

  const create = async (options: { shell?: boolean } = {}): Promise<void> => {
    context = configureHouseReturn({ hash: `#once=${VALUE}`, ...options });
    fixture = TestBed.createComponent(KcHouseReturnComponent);
    fixture.detectChanges();
    await settle(fixture);
  };
  const root = (): Element => fixture.nativeElement as Element;
  const button = (id: string): HTMLButtonElement | null => root().querySelector<HTMLButtonElement>(`#${id}`);
  const click = async (id: string): Promise<void> => {
    button(id)!.click();
    await settle(fixture);
  };
  const answer = async (status: number): Promise<void> => {
    context.http.expectOne(ONCE).flush(null, { status, statusText: 'x' });
    await settle(fixture);
  };

  beforeEach(() => globalThis.sessionStorage.clear());
  afterEach(() => {
    context.http.verify();
    TestBed.resetTestingModule();
  });

  it('takes the value out of the address, says what the link gives and uses nothing before a click', async () => {
    await create();

    expect(TestBed.inject(DOCUMENT).defaultView!.location.hash).toBe('');
    expect(textOf(root())).toContain(ABOUT);
    expect(root().innerHTML).not.toContain(VALUE);
    expect(button('kc-house-open')).not.toBeNull();
    expect(context.http.match(() => true)).toEqual([]);
  });

  it('uses the link once also on a double click, then goes to the start page', async () => {
    await create();
    const go = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    button('kc-house-open')!.click();
    button('kc-house-open')!.click();
    await settle(fixture);
    const call = context.http.expectOne(ONCE);
    expect(call.request.body).toEqual({ value: VALUE });
    call.flush(null, { status: 204, statusText: 'x' });
    await settle(fixture);
    context.http.expectOne(SESSION).flush({ state: 'SignedIn' });
    await settle(fixture);

    expect(go).toHaveBeenCalledWith('/', { replaceUrl: true });
  });

  it('says in one place that the link is no longer valid and how to get a new one', async () => {
    await create();
    await click('kc-house-open');

    await answer(409);

    expect(textOf(root())).toContain(INVALID);
    expect(textOf(root())).not.toContain('--emergency-link');
    expect(button('kc-house-open')).toBeNull();
    expect(button('kc-house-retry')).toBeNull();
    expect(root().querySelector('#kc-house-back')).not.toBeNull();
  });

  it.each([0, 500, 503])('offers another try without a reload after status %s', async (status) => {
    await create();
    await click('kc-house-open');
    await answer(status);
    expect(textOf(root())).toContain(FAILED);

    await click('kc-house-retry');

    const call = context.http.expectOne(ONCE);
    expect(call.request.body).toEqual({ value: VALUE });
    call.flush(null, { status: 409, statusText: 'x' });
    await settle(fixture);
    expect(textOf(root())).toContain(INVALID);
  });

  it('offers another try when there were too many', async () => {
    await create();
    await click('kc-house-open');

    await answer(429);

    expect(textOf(root())).toContain('Too many');
    expect(button('kc-house-retry')).not.toBeNull();
  });
});
