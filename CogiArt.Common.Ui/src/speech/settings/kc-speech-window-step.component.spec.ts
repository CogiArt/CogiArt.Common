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
import { kcEncodeWindowReference } from '../../llm/shared/llm-window-reference.helper';
import { KcSpeechWindowStepComponent } from './kc-speech-window-step.component';

const SETTINGS_URL = '/api/speech/settings';

describe('KcSpeechWindowStepComponent', () => {
  let fixture: ComponentFixture<KcSpeechWindowStepComponent>;
  let http: HttpTestingController;
  let ended: boolean[];

  const open = async (reference: string, settings: object = {}, proofPerChange = true): Promise<void> => {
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
    http.expectOne('/api/speech/status').flush({ engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready' });
    http.expectOne('/api/llm/administration').flush({ proofPerChange });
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

  it('names the voice and changes nothing else, also while speech is off and a cloud model is stored', async () => {
    await open(`voice-${kcEncodeWindowReference('supertonic:F4')}`, { engine: 'None', recognitionModel: 'cloud-openai', usableCloudModels: ['cloud-openai'] });

    expect(held()).toMatchObject({ text: 'settings.speech.step-voice', target: 'Voice F4 (female)' });
    const write = http.expectOne({ method: 'PUT', url: SETTINGS_URL });
    expect(write.request.body).toEqual({ engine: 'None', replyVoice: 'supertonic:F4' });
    write.flush(null, giveUp);
  });

  it('agrees to the cloud service the server names, with its host in the proof', async () => {
    await open('agree-recognition', { cloudQuestions: [{ kind: 'recognition', service: 'OpenAI', host: 'api.openai.com' }] });

    expect(held()).toMatchObject({ text: 'settings.speech.step-agree', target: 'OpenAI', host: 'api.openai.com' });
    http.expectOne('/api/speech/settings/cloud-consent').flush(null, giveUp);
    await settle(fixture);

    expect(ended).toEqual([false]);
  });

  it('changes nothing where a change takes no proof of its own', async () => {
    await open('correction-on', {}, false);

    http.expectNone({ method: 'PUT', url: SETTINGS_URL });
    expect(held()).toBeUndefined();
  });

  it('sends nothing for a reference it cannot read', async () => {
    await open('engine-other');

    http.expectNone({ method: 'PUT', url: SETTINGS_URL });
    expect(held()).toBeUndefined();
  });
  const choose = `model-LocalStt-${kcEncodeWindowReference('cloud-openai')}`;
  const usable = { usableCloudModels: ['cloud-openai'] };
  const openAi = [{ model: 'cloud-openai', host: 'stt.example.test' }];
  const NAMED = 'OpenAI (GPT Transcribe) – stt.example.test';

  it('names the provider and the machine the recordings go to where no agreement is kept', async () => {
    await open(choose, { ...usable, cloudModelRecipients: openAi });

    expect(held()).toMatchObject({ text: 'settings.speech.step-model', target: NAMED, host: 'stt.example.test' });
    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, giveUp);
    await settle(fixture);
  });

  it('keeps the named machine out of the change where no agreement is kept', async () => {
    await open(choose, { ...usable, cloudModelRecipients: openAi });

    const write = http.expectOne({ method: 'PUT', url: SETTINGS_URL });
    expect(write.request.body).not.toHaveProperty('recognitionHost');
    write.flush(null, giveUp);
  });

  it('says that the address is unknown instead of leaving a gap', async () => {
    await open(choose, usable);

    expect(held()).toMatchObject({ text: 'settings.speech.step-model-unnamed', target: 'OpenAI (GPT Transcribe)' });
    expect(held()?.host).toBeUndefined();
    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, giveUp);
  });

  it('names the recipient also when speech is switched on with a cloud model', async () => {
    await open('engine-LocalStt', { ...usable, engine: 'None', recognitionModel: 'cloud-openai', cloudModelRecipients: openAi });

    expect(held()).toMatchObject({ text: 'settings.speech.step-model', target: NAMED });
    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, giveUp);
  });

  it('names the recipient also when speech is switched on where choosing was an agreement', async () => {
    await open('engine-LocalStt', { ...usable, engine: 'None', recognitionModel: 'cloud-openai', cloudModelHosts: openAi });

    expect(held()).toMatchObject({ text: 'settings.speech.step-model', target: NAMED, host: 'stt.example.test' });
    const write = http.expectOne({ method: 'PUT', url: SETTINGS_URL });
    expect(write.request.body).not.toHaveProperty('recognitionHost');
    write.flush(null, giveUp);
  });

});
