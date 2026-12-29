// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NEVER } from 'rxjs';
import { KC_WAIT } from '../../core';
import { settle } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcWindowStep } from '../../auth/own-proof/kc-window-step.service';
import { KcSpeechWindowStepComponent } from './kc-speech-window-step.component';

const SETTINGS_URL = '/api/speech/settings';

describe('KcSpeechWindowStepComponent', () => {
  let fixture: ComponentFixture<KcSpeechWindowStepComponent>;
  let http: HttpTestingController;
  let ended: boolean[];

  const open = async (reference: string, settings: object = {}, status: object = {}): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcSpeechWindowStepComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestTranslation(), kcTestConfig(), { provide: KC_WAIT, useValue: () => NEVER }],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    ended = [];
    fixture = TestBed.createComponent(KcSpeechWindowStepComponent);
    fixture.componentRef.setInput('reference', reference);
    fixture.componentInstance.stepEnded.subscribe((done) => ended.push(done));
    await settle(fixture);
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush({ engine: 'LocalStt', usableCloudModels: [], ...settings });
    http.expectOne('/api/speech/status').flush({ engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready', ...status });
    await settle(fixture);
  };

  const held = () => TestBed.inject(KcWindowStep).current()?.action;
  const giveUp = { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } };

  it('sends the change with the step held, which names it, and counts a given-up proof as given up', async () => {
    await open('correction-on');

    expect(held()?.text).toBe('settings.speech.step-correction-on');
    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, giveUp);
    await settle(fixture);

    expect(ended).toEqual([false]);
    expect(held()).toBeUndefined();
  });

  it('agrees to the cloud service the server names, with its host in the proof', async () => {
    await open('agree-recognition', { cloudQuestions: [{ kind: 'recognition', service: 'OpenAI', host: 'api.openai.com' }] });

    expect(held()).toMatchObject({ text: 'settings.speech.step-agree', target: 'OpenAI', host: 'api.openai.com' });
    http.expectOne('/api/speech/settings/cloud-consent').flush(null, giveUp);
    await settle(fixture);

    expect(ended).toEqual([false]);
  });

  it('names the models and their size before a download', async () => {
    await open('install', {}, { missingModels: [{ id: 'parakeet-tdt-0.6b-v3-int8', sizeBytes: 670_000_000, source: 's', licence: 'l', state: 'Missing', failure: null }] });

    expect(held()?.target).toMatch(/MB/);
    http.expectOne('/api/speech/models/install').flush(null, giveUp);
    await settle(fixture);

    expect(ended).toEqual([false]);
  });

  it('sends nothing for a reference it cannot read', async () => {
    await open('engine-other');

    http.expectNone({ method: 'PUT', url: SETTINGS_URL });
    expect(held()).toBeUndefined();
  });
});
