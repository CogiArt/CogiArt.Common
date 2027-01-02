// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KC_OWN_PROOF_ACTION } from '../../auth/own-proof/kc-own-proof-action.token';
import { KcWindowStep } from '../../auth/own-proof/kc-window-step.service';
import { KcAppMaskWindowStepComponent } from './kc-app-mask-window-step.component';

const CLIENTS_URL = '/api/app-link/clients';
const ID = '0f8fad5b-d9cb-469f-a165-70867728950e';
const CLIENT = { id: ID, label: 'Ratio', state: 'Active', createdUtc: '2026-01-01T00:00:00Z', codeExpiresUtc: '2026-01-01T00:00:00Z', sharedSections: [], maskKinds: ['lastName', 'street'] };

describe('KcAppMaskWindowStepComponent', () => {
  let fixture: ComponentFixture<KcAppMaskWindowStepComponent>;
  let http: HttpTestingController;
  let ended: boolean[];

  const open = async (reference: string): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcAppMaskWindowStepComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestTranslation(), kcTestConfig()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    ended = [];
    fixture = TestBed.createComponent(KcAppMaskWindowStepComponent);
    fixture.componentRef.setInput('reference', reference);
    fixture.componentInstance.stepEnded.subscribe((done) => ended.push(done));
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush({ clients: [CLIENT] });
    await settle(fixture);
  };

  const URL_OF = `${CLIENTS_URL}/${ID}/masking`;
  const error = () => (fixture.nativeElement as HTMLElement).querySelector('.alert-danger');

  it('allows exactly the details the proof names', async () => {
    await open('on-' + ID);

    const sent = http.expectOne({ method: 'POST', url: URL_OF });
    expect(sent.request.body).toEqual({ kinds: ['lastName', 'street'] });
    expect(sent.request.context.get(KC_OWN_PROOF_ACTION)).toMatchObject({
      target: 'Ratio',
      lines: ['app-link.about-me.field.last-name', 'app-link.about-me.field.street'],
    });
    sent.flush(null);
    await settle(fixture);

    expect(ended).toEqual([true]);
  });

  it('takes them back with the step held, so that the server asks for the proof', async () => {
    await open('off-' + ID);

    const sent = http.expectOne({ method: 'DELETE', url: URL_OF });
    expect(TestBed.inject(KcWindowStep).current()).toMatchObject({ method: 'DELETE', action: { target: 'Ratio' } });
    sent.flush(null);
    await settle(fixture);

    expect(ended).toEqual([true]);
    expect(TestBed.inject(KcWindowStep).current()).toBeNull();
  });

  it.each(['on-', 'off-'])('counts a given-up proof as given up (%s)', async (what) => {
    await open(what + ID);

    http.expectOne(URL_OF).flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
    await settle(fixture);

    expect(ended).toEqual([false]);
  });

  it('shows why when the list of details has changed meanwhile', async () => {
    await open('on-' + ID);

    http.expectOne(URL_OF).flush({ title: 'appLinkMaskKindsChanged' }, { status: 409, statusText: 'Conflict' });
    await settle(fixture);

    expect(error()).not.toBeNull();
    expect(ended).toEqual([]);
  });

  it.each(['on-another', ID, ''])('changes nothing for the reference «%s»', async (reference) => {
    await open(reference);

    http.expectNone(URL_OF);
    expect(error()).not.toBeNull();
  });
});
