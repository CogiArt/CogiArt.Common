// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Provider } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { KC_OWN_PROOF_ACTION } from '../../auth/own-proof/kc-own-proof-action.token';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { settle, textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcConversationRetentionCardComponent } from './kc-conversation-retention-card.component';

const URL = '/api/conversation-retention';
const CHOICES = [5, 30, 92, 180, 365];
const stored = (days: number, pendingDays: number | null = null, pendingFromUtc: string | null = null) => ({
  days,
  choices: CHOICES,
  pendingDays,
  pendingFromUtc,
  proofPerChange: true,
});
/** An app where a change takes no proof of its own. */
const unproven = (days: number) => ({ ...stored(days), proofPerChange: false });

describe('KcConversationRetentionCardComponent', () => {
  let fixture: ComponentFixture<KcConversationRetentionCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (answer: object | null = stored(92), more: Provider[] = []): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcConversationRetentionCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({}), kcTestTranslation(), ...more],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcConversationRetentionCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    const request = http.expectOne(URL);
    if (answer === null) {
      request.flush('', { status: 500, statusText: 'Server Error' });
    } else {
      request.flush(answer);
    }
    await settle(fixture);
  };

  afterEach(() => {
    TestBed.inject(NgbModal).dismissAll();
    http.verify();
  });

  const select = (): HTMLSelectElement => host.querySelector('#kc-retention-days') as HTMLSelectElement;
  const choose = async (days: number): Promise<void> => {
    select().value = String(days);
    select().dispatchEvent(new Event('change'));
    await settle(fixture);
  };
  const dialog = (): HTMLElement | null => document.querySelector('kc-confirm-dialog');
  const press = async (selector: string): Promise<void> => {
    (dialog()?.querySelector(selector) as HTMLButtonElement).click();
    await settle(fixture);
  };
  const answerAndReload = async (method: string, url: string, next: object): Promise<unknown> => {
    const request = http.expectOne({ method, url });
    request.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: URL }).flush(next);
    await settle(fixture);
    return request.request.body;
  };

  it('shows the value in force with the five choices and no waiting value', async () => {
    await create();

    expect(select().value).toBe('92');
    expect(Array.from(select().options, (option) => Number(option.value))).toEqual(CHOICES);
    expect(host.querySelector('#kc-retention-pending')).toBeNull();
  });

  it('stores a longer time at once without a question', async () => {
    await create();

    await choose(365);

    expect(dialog()).toBeNull();
    expect(await answerAndReload('PUT', URL, stored(365))).toEqual({ days: 365 });
    expect(select().value).toBe('365');
  });

  it('sends a shorter time with the words of the one proof window and asks no question of its own', async () => {
    await create();

    await choose(30);

    expect(dialog()).toBeNull();
    const request = http.expectOne({ method: 'PUT', url: URL });
    expect(request.request.body).toEqual({ days: 30 });
    expect(request.request.context.get(KC_OWN_PROOF_ACTION)).toMatchObject({ text: 'app-link.retention.shorten-message', button: 'app-link.retention.shorten-confirm', target: '30' });
    request.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: URL }).flush(stored(92, 30, '2026-03-02T08:00:00Z'));
    await settle(fixture);
    expect(select().value).toBe('30');
    expect(textOf(host.querySelector('#kc-retention-pending') as HTMLElement)).toContain('2026');
  });

  it('shows the stored time again and no error after a given-up proof', async () => {
    await create();

    await choose(5);
    http.expectOne({ method: 'PUT', url: URL }).flush('', { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
    http.expectOne({ method: 'GET', url: URL }).flush(stored(92));
    await settle(fixture);

    expect(select().value).toBe('92');
    expect(select().disabled).toBe(false);
    expect(textOf(host)).not.toContain('Not saved');
  });

  it('opens the protected window for a shorter time inside a frame and sends nothing itself', async () => {
    let done = (): void => undefined;
    const confirm = vi.fn(() => new Promise<void>((resolve) => (done = resolve)));
    await create(stored(92), [{ provide: KC_FRAME_OUTSIDE, useValue: { confirm } }]);
    fixture.componentRef.setInput('windowAt', '/home');

    await choose(30);

    expect(confirm).toHaveBeenCalledWith({ at: '/home', kind: 'retention-shorten', ref: '30' });
    expect(select().disabled).toBe(true);
    done();
    await settle(fixture);
    http.expectOne({ method: 'GET', url: URL }).flush(stored(92));
    await settle(fixture);
    expect(select().value).toBe('92');
    expect(select().disabled).toBe(false);
  });

  it('asks first where a change takes no proof of its own, and sends the shorter time only after the yes', async () => {
    await create(unproven(92));

    await choose(30);
    expect(textOf(dialog()?.querySelector('.modal-body') as HTMLElement)).toContain('30');
    http.expectNone({ method: 'PUT', url: URL });
    await press('.btn-danger');

    expect(await answerAndReload('PUT', URL, unproven(92))).toEqual({ days: 30 });
  });

  it('asks in its own dialog inside a frame too where a change takes no proof, and sends nothing after a cancel', async () => {
    const confirm = vi.fn(() => Promise.resolve());
    await create(unproven(92), [{ provide: KC_FRAME_OUTSIDE, useValue: { confirm } }]);
    fixture.componentRef.setInput('windowAt', '/home');

    await choose(30);
    await press('.cancel-btn');

    expect(confirm).not.toHaveBeenCalled();
    expect(select().value).toBe('92');
    expect(select().disabled).toBe(false);
  });

  it('takes a waiting value back', async () => {
    await create(stored(92, 30, '2026-03-02T08:00:00Z'));

    (host.querySelector('#kc-retention-take-back') as HTMLButtonElement).click();
    await answerAndReload('DELETE', `${URL}/pending`, stored(92));

    expect(select().value).toBe('92');
    expect(host.querySelector('#kc-retention-pending')).toBeNull();
  });

  it('says that nothing waits any more and loads again', async () => {
    await create(stored(92, 30, '2026-03-02T08:00:00Z'));

    (host.querySelector('#kc-retention-take-back') as HTMLButtonElement).click();
    http.expectOne({ method: 'DELETE', url: `${URL}/pending` }).flush('', { status: 409, statusText: 'Conflict' });
    http.expectOne({ method: 'GET', url: URL }).flush(stored(30));
    await settle(fixture);

    expect(select().value).toBe('30');
    expect(textOf(host)).toContain('nothing to take back');
  });

  it('shows an empty choice while there is no value in force', async () => {
    await create({ days: null, choices: CHOICES, pendingDays: null, pendingFromUtc: null });

    expect(select().value).toBe('');
    expect(select().selectedOptions[0].hidden).toBe(true);
  });

  it('says that a save failed and shows the stored time again', async () => {
    await create();

    await choose(180);
    http.expectOne({ method: 'PUT', url: URL }).flush('', { status: 500, statusText: 'Server Error' });
    http.expectOne({ method: 'GET', url: URL }).flush(stored(92));
    await settle(fixture);

    expect(select().value).toBe('92');
    expect(textOf(host)).toContain('Not saved');
  });

  it('offers to load again when the setting cannot be read and offers no choice', async () => {
    await create(null);

    expect(select()).toBeNull();
    (host.querySelector('#kc-retention-reload') as HTMLButtonElement).click();
    http.expectOne(URL).flush(stored(92));
    await settle(fixture);
    expect(select().value).toBe('92');
  });
});
