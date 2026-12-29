// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { NEVER } from 'rxjs';
import { KC_WAIT } from '../../core';
import { settle } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcSpeechWindowStepComponent } from './kc-speech-window-step.component';

const SETTINGS_URL = '/api/speech/settings';

describe('KcSpeechWindowStepComponent', () => {
  let fixture: ComponentFixture<KcSpeechWindowStepComponent>;
  let http: HttpTestingController;
  let ended: boolean[];
  let result: { resolve: (value: unknown) => void; reject: () => void };

  const open = async (reference: string): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcSpeechWindowStepComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestTranslation(), kcTestConfig(), { provide: KC_WAIT, useValue: () => NEVER }],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    const answer = new Promise<unknown>((resolve, reject) => (result = { resolve, reject }));
    vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue({ componentInstance: { configure: vi.fn() }, result: answer, dismiss: vi.fn() } as unknown as NgbModalRef);
    ended = [];
    fixture = TestBed.createComponent(KcSpeechWindowStepComponent);
    fixture.componentRef.setInput('reference', reference);
    fixture.componentInstance.stepEnded.subscribe((done) => ended.push(done));
    await settle(fixture);
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush({ engine: 'LocalStt', usableCloudModels: [] });
    http.expectOne('/api/speech/status').flush({ engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready' });
    await settle(fixture);
  };

  it('changes nothing by being opened, and nothing on a no', async () => {
    await open('engine-None');

    http.expectNone({ method: 'PUT', url: SETTINGS_URL });
    result.reject();
    await settle(fixture);

    expect(ended).toEqual([false]);
    http.expectNone({ method: 'PUT', url: SETTINGS_URL });
  });

  it('counts a given-up proof as given up', async () => {
    await open('correction-on');

    result.resolve(true);
    await settle(fixture);
    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
    await settle(fixture);

    expect(ended).toEqual([false]);
  });
});
