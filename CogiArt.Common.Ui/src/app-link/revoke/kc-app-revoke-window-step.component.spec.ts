// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcAppRevokeWindowStepComponent } from './kc-app-revoke-window-step.component';

const CLIENTS_URL = '/api/app-link/clients';
const ID = '0f8fad5b-d9cb-469f-a165-70867728950e';
const CLIENT = { id: ID, label: 'Ratio', state: 'Active', createdUtc: '2026-01-01T00:00:00Z', codeExpiresUtc: '2026-01-01T00:00:00Z', sharedSections: [] };

describe('KcAppRevokeWindowStepComponent', () => {
  let fixture: ComponentFixture<KcAppRevokeWindowStepComponent>;
  let http: HttpTestingController;
  let ended: boolean[];

  const open = async (reference: string): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcAppRevokeWindowStepComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestTranslation(), kcTestConfig()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    ended = [];
    fixture = TestBed.createComponent(KcAppRevokeWindowStepComponent);
    fixture.componentRef.setInput('reference', reference);
    fixture.componentInstance.stepEnded.subscribe((done) => ended.push(done));
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush({ clients: [CLIENT] });
    await settle(fixture);
  };

  it('disconnects the app the server has under the reference and is done', async () => {
    await open(ID);

    http.expectOne({ method: 'DELETE', url: CLIENTS_URL + '/' + ID }).flush(null);
    await settle(fixture);

    expect(ended).toEqual([true]);
  });

  it('counts a given-up proof as given up', async () => {
    await open(ID);

    http.expectOne({ method: 'DELETE', url: CLIENTS_URL + '/' + ID }).flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
    await settle(fixture);

    expect(ended).toEqual([false]);
  });

  it('disconnects nothing for a reference the server does not know', async () => {
    await open('another');

    http.expectNone({ method: 'DELETE', url: CLIENTS_URL + '/' + ID });
    expect((fixture.nativeElement as HTMLElement).querySelector('.alert-danger')).not.toBeNull();
  });
});
