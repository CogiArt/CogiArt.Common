// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { fakeHouseWay } from '../testing/house-way.testing';
import { KC_HOUSE_MAY_NOT_ALLOW_KEY } from './kc-house.constants';

const forbidden = (headers: Record<string, string> = {}): HttpErrorResponse => new HttpErrorResponse({ status: 403, headers: new HttpHeaders(headers) });

describe('KcHouseWayService: may the owner allow', () => {
  it('names the sentence in the catalogues', () => expect(KC_HOUSE_MAY_NOT_ALLOW_KEY).toBe('auth.house.restricted-proof'));

  it('says yes for a normal session', () => {
    const fake = fakeHouseWay({ kind: 'fresh' });
    fake.way.takeFromAddress();

    expect(fake.way.mayAllow()).toBe(true);
  });

  it('says no to a proof with an emergency sign-in, and yes to signing in', () => {
    const proof = fakeHouseWay({ kind: 'fresh', restricted: true });
    proof.way.takeFromAddress();
    const signIn = fakeHouseWay({ kind: 'open', restricted: true });
    signIn.way.takeFromAddress();

    expect(proof.way.mayAllow()).toBe(false);
    expect(signIn.way.mayAllow()).toBe(true);
  });

  it('says no after the house forbade the yes, until the next request', async () => {
    const fake = fakeHouseWay({ kind: 'fresh', answers: [forbidden()] });
    fake.way.takeFromAddress();

    await expect(fake.way.approveFresh()).rejects.toBeInstanceOf(HttpErrorResponse);
    expect(fake.way.mayAllow()).toBe(false);

    fake.expire();
    fake.arrive('fresh');
    expect(fake.way.mayAllow()).toBe(true);
  });

  it.each(['proof', 'required'])('takes a cancelled or missing proof (%s) for no refusal of the session', async (mark) => {
    const fake = fakeHouseWay({ kind: 'fresh', answers: [forbidden({ 'X-Kc-Fresh-Sign-In': mark })] });
    fake.way.takeFromAddress();

    await expect(fake.way.approveFresh()).rejects.toBeInstanceOf(HttpErrorResponse);

    expect(fake.way.mayAllow()).toBe(true);
  });
});
