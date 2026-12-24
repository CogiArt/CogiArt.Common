// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { configureLinkedSignIn, LinkedSignInContext, post, signInAddresses, tickShell } from '../auth/linked-sign-in/linked-sign-in.testing';
import { settle, textOf } from '../testing/dom.testing';
import { configureHouseReturn, HOUSE_PAGE, HouseReturnContext } from './house-return.testing';
import { KC_HOUSE_CHANNEL } from './kc-house-channel.token';
import { KcHouseProofComponent } from './kc-house-proof.component';

const ATTEMPT = 'b'.repeat(32);
const RELEASE = 'R'.repeat(43);
const SOURCE = '/api/app-link/sign-in/source';
const FRESH_START = '/api/app-link/sign-in/fresh/start';
const FINISH = '/api/app-link/sign-in/finish';
const REQUEST = 'cogiart-signin1.request~1';

interface Outcome {
  confirmed: number;
  cancelled: number;
}

const watch = (fixture: ComponentFixture<KcHouseProofComponent>): Outcome => {
  const outcome = { confirmed: 0, cancelled: 0 };
  fixture.componentInstance.confirmed.subscribe(() => outcome.confirmed++);
  fixture.componentInstance.cancelled.subscribe(() => outcome.cancelled++);
  return outcome;
};
const element = <T extends Element>(fixture: ComponentFixture<unknown>, id: string): T | null => (fixture.nativeElement as Element).querySelector<T>(`#${id}`);

describe('KcHouseProofComponent in a plain browser', () => {
  let context: HouseReturnContext;
  let fixture: ComponentFixture<KcHouseProofComponent>;
  let outcome: Outcome;

  beforeEach(async () => {
    context = configureHouseReturn({ path: '/settings' });
    fixture = TestBed.createComponent(KcHouseProofComponent);
    outcome = watch(fixture);
    fixture.detectChanges();
    context.http.expectOne(SOURCE).flush({ name: 'Our house', returnOrigin: null });
    await settle(fixture);
  });
  afterEach(() => {
    context.http.verify();
    TestBed.resetTestingModule();
  });

  const link = (): HTMLAnchorElement => element<HTMLAnchorElement>(fixture, 'kc-house-proof-link')!;
  const value = (): string => link().getAttribute('href')!.split('#start.')[1];
  const press = (): void => {
    link().addEventListener('click', (event) => event.preventDefault(), { once: true });
    link().click();
  };
  const yes = (): unknown[] => context.posted.filter((message) => message.type === 'yes');

  it('leads with a real link into a tab of its own, with a value of 128 bits, and has no field', () => {
    expect(link().getAttribute('href')).toMatch(/^\/from-house#start\.[0-9a-f]{32}$/);
    expect(link().getAttribute('target')).toBe('_blank');
    expect(link().getAttribute('rel')).toBe('noopener');
    expect((fixture.nativeElement as Element).querySelector('input')).toBeNull();
    expect(textOf(fixture.nativeElement as Element)).toContain('Our house');
  });

  it('says yes once, only for its own value and only after its link was clicked', () => {
    context.hear({ type: 'who', value: value() });
    expect(yes()).toEqual([]);
    press();
    context.hear({ type: 'who', value: 'd'.repeat(32) });
    context.hear({ type: 'who', value: value() });
    context.hear({ type: 'who', value: value() });

    expect(yes()).toEqual([{ type: 'yes', value: value() }]);
  });

  it('repeats the call only for the attempt that was started for it', () => {
    press();
    context.hear({ type: 'fresh', attemptId: ATTEMPT });
    context.hear({ type: 'started', value: 'd'.repeat(32), attemptId: 'e'.repeat(32) });
    context.hear({ type: 'fresh', attemptId: 'e'.repeat(32) });
    expect(outcome.confirmed).toBe(0);

    context.hear({ type: 'started', value: value(), attemptId: ATTEMPT });
    context.hear({ type: 'fresh', attemptId: ATTEMPT });

    expect(outcome.confirmed).toBe(1);
  });

  it('takes the owner’s word for trying again and for giving up', () => {
    element<HTMLButtonElement>(fixture, 'kc-house-proof-continue')!.click();
    element<HTMLButtonElement>(fixture, 'kc-house-proof-cancel')!.click();

    expect(outcome).toEqual({ confirmed: 1, cancelled: 1 });
  });
});

describe('KcHouseProofComponent in the client shell', () => {
  let context: LinkedSignInContext;
  let fixture: ComponentFixture<KcHouseProofComponent>;
  let outcome: Outcome;

  const create = async (signIn: boolean): Promise<void> => {
    context = configureLinkedSignIn({ signIn }, [{ provide: KC_HOUSE_CHANNEL, useValue: () => ({ postMessage: () => undefined, listen: () => undefined, close: () => undefined }) }]);
    fixture = TestBed.createComponent(KcHouseProofComponent);
    outcome = watch(fixture);
    fixture.detectChanges();
    context.http.expectOne(SOURCE).flush({ name: 'Our house', returnOrigin: null });
    await tickShell();
    fixture.detectChanges();
  };
  const ask = async (): Promise<void> => {
    element<HTMLButtonElement>(fixture, 'kc-house-proof-ask')!.click();
    context.http.expectOne(FRESH_START).flush({ attemptId: ATTEMPT, request: REQUEST, housePage: HOUSE_PAGE });
    await tickShell();
    await tickShell();
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    context.http.verify();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('asks through the shell, finishes and repeats the call without a new tab', async () => {
    await create(true);
    expect(element(fixture, 'kc-house-proof-link')).toBeNull();

    await ask();
    expect(signInAddresses(context.shell)).toEqual([`/__shell/sign-in?mode=visible#${REQUEST}`]);
    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
    const finish = context.http.expectOne(FINISH);
    expect(finish.request.body).toEqual({ attemptId: ATTEMPT, release: RELEASE });
    finish.flush({ kind: 'fresh' });
    await tickShell();

    expect(outcome.confirmed).toBe(1);
  });

  it('says that nothing was allowed when the house refuses', async () => {
    await create(true);
    await ask();

    await post(context.shell, { type: 'sign-in-result', status: 'refused' });
    fixture.detectChanges();

    expect(textOf(fixture.nativeElement as Element)).toContain('Nothing was allowed');
    expect(outcome.confirmed).toBe(0);
  });

  it('lets the owner ask again when the shell stays silent or could not pass it on', async () => {
    await create(true);
    await ask();
    await vi.advanceTimersByTimeAsync(600_000);
    fixture.detectChanges();
    expect(element<HTMLButtonElement>(fixture, 'kc-house-proof-ask')!.disabled).toBe(false);
    expect(textOf(fixture.nativeElement as Element)).toContain('no longer valid');

    await ask();
    await post(context.shell, { type: 'sign-in-result', status: 'failed', reason: 'busy' });
    fixture.detectChanges();

    expect(textOf(fixture.nativeElement as Element)).toContain('no longer valid');
  });

  it('asks for an update where the shell cannot pass a sign-in on', async () => {
    await create(false);

    expect(element(fixture, 'kc-house-proof-link')).toBeNull();
    expect(element(fixture, 'kc-house-proof-ask')).toBeNull();
    expect(textOf(fixture.nativeElement as Element)).toContain('Update');
  });
});
