// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { KcHouseWayService } from '../../house-way/kc-house-way.service';
import { KcSignInAnswerService } from './kc-sign-in-answer.service';
import { APPROVE_URL, configureLinkedSignIn, LinkedSignInContext, post, RELEASE, signInAddresses, tickShell } from './linked-sign-in.testing';

const RELEASE_43 = 'R'.repeat(43);
const APP = 'https://app.example';
const fresh = (number: string): string => `cogiart-signin1.${'a'.repeat(32)}.${number.repeat(32)}.${'c'.repeat(64)}.fresh`;
const request = (mode: string, ref: string, number = '1', origin: string | undefined = APP): Record<string, unknown> => ({
  type: 'sign-in-request', ref, from: 'write', mode, request: fresh(number), origin,
});
const answer = (ref: string, status: string): string => `/__shell/sign-in-result?ref=${ref}&status=${status}`;

describe('KcSignInAnswerService with a request for a proof', () => {
  let context: LinkedSignInContext;
  let way: KcHouseWayService;
  let went: string[];

  beforeEach(async () => {
    vi.useFakeTimers();
    context = configureLinkedSignIn();
    went = [];
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockImplementation((url) => (went.push(String(url)), Promise.resolve(true)));
    way = TestBed.inject(KcHouseWayService);
    TestBed.inject(KcSignInAnswerService).start();
    await tickShell();
  });
  afterEach(() => {
    context.http.verify();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  const answers = (): string[] => signInAddresses(context.shell);

  it('refuses a silent one without asking anything', async () => {
    await post(context.shell, request('silent', '1'));

    expect(answers()).toEqual([answer('1', 'refused')]);
    expect(way.shown()).toBeNull();
    expect(RELEASE).not.toBe('');
  });

  it('hands a visible one to the house page and never approves it by itself', async () => {
    await post(context.shell, request('visible', '1'));

    expect(way.shown()).toEqual({ ask: { request: fresh('1'), askingOrigin: APP }, kind: 'fresh' });
    expect(went).toEqual(['/allow']);
    expect(answers()).toEqual([]);
    expect(context.http.match(APPROVE_URL)).toEqual([]);
  });

  it('answers the shell with what the page leaves with, and only once', async () => {
    await post(context.shell, request('visible', '1'));
    const allowed = way.approveFresh();
    context.http.expectOne('/api/app-link/sign-in/approve-fresh').flush({ status: 'done', release: RELEASE_43, returnAddress: null });
    const said = await allowed;
    way.leave(said);
    way.leave(said);
    await tickShell();

    expect(answers()).toEqual([`${answer('1', 'done')}#${RELEASE_43}`]);
  });

  it('keeps the one in use and refuses the other; a newer one of the same window replaces an unused one', async () => {
    await post(context.shell, request('visible', '1'));
    await post(context.shell, request('visible', '2', '2'));
    expect(answers()).toEqual([answer('1', 'refused')]);

    way.hold();
    await post(context.shell, request('visible', '3', '3'));
    await post(context.shell, request('visible', '4', '4', 'https://other.example'));

    expect(answers()).toEqual([answer('1', 'refused'), answer('3', 'refused'), answer('4', 'refused')]);
    expect(way.shown()?.ask.request).toBe(fresh('2'));
  });

  it('answers refused when the five minutes pass', async () => {
    await post(context.shell, request('visible', '1'));

    await vi.advanceTimersByTimeAsync(300_000);

    expect(answers()).toEqual([answer('1', 'refused')]);
  });

  it('refuses one in the hidden page of the house, which shows nothing', async () => {
    TestBed.inject(KcSignInAnswerService).start(true);

    await post(context.shell, request('visible', '1'));

    expect(answers()).toEqual([answer('1', 'refused')]);
    expect(went).toEqual([]);
  });

  it('refuses one without a known origin', async () => {
    await post(context.shell, request('visible', '1', '1', ''));

    expect(answers()).toEqual([answer('1', 'refused')]);
    expect(way.shown()).toBeNull();
  });
});
