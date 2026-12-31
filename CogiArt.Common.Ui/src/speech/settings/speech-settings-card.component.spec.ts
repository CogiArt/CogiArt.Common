// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcLinkedRefreshService } from '../../core/linked/kc-linked-refresh.service';
import { of } from 'rxjs';
import { TranslateService } from '@ngx-translate/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NEVER } from 'rxjs';
import type { Mock } from 'vitest';
import { KC_ERROR_HANDLED_BY_APP, KC_WAIT, KcNotifier } from '../../core';
import { SpeechSettings } from '../shared/speech-settings.interface';
import { SpeechStatus } from '../shared/speech-status.interface';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { SpeechSettingsCardComponent } from './speech-settings-card.component';
import { APP_HANDLED_BODY, APP_HANDLED_STATUS, handledByTestApp } from '../../testing/handled-by-app.testing';

const SETTINGS_URL = '/api/speech/settings';
const STATUS_URL = '/api/speech/status';
const LOCAL: SpeechSettings = {
  engine: 'LocalStt',
  spokenReplies: true,
  replyVoice: 'supertonic:F1',
  aiCorrection: true,
  cleanup: false,
  cleanupService: 'Ready',
  cleanupOftenSlow: false,
  recognitionModel: 'parakeet-tdt-0.6b-v3-int8',
  usableCloudModels: ['cloud-groq'],
};
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const READY: SpeechStatus = { engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready' };

describe('SpeechSettingsCardComponent', () => {
  let fixture: ComponentFixture<SpeechSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> };

  let held: SpeechSettings;

  const create = async (
    settings: SpeechSettings | null = LOCAL,
    status: SpeechStatus = READY,
    appNotifier: KcNotifier | null = null,
    outside?: object,
  ): Promise<void> => {
    held = settings ?? LOCAL;
    notifier = { error: vi.fn<(textKey: string) => void>(), success: vi.fn<(textKey: string) => void>() };
    TestBed.configureTestingModule({
      imports: [SpeechSettingsCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig({ notifier: appNotifier ?? notifier }),
        kcTestTranslation(),
        { provide: KC_WAIT, useValue: () => NEVER },
        ...(outside ? [{ provide: KC_FRAME_OUTSIDE, useValue: outside }] : []),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SpeechSettingsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    if (settings === null) {
      http.expectOne(SETTINGS_URL).flush(null, { status: 500, statusText: 'x' });
    } else {
      http.expectOne(SETTINGS_URL).flush(settings);
    }
    http.expectOne(STATUS_URL).flush(status);
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const engine = (): HTMLSelectElement => field<HTMLSelectElement>('kc-speech-engine');
  const errorText = (): string => textOf(field('kc-speech-error'));
  // A change that does not choose the engine reads the settings first; unless a test says otherwise they are still as loaded.
  const answerRead = async (): Promise<void> => {
    http.match((request) => request.url === SETTINGS_URL && request.method === 'GET').forEach((request) => request.flush(held));
    await settle(fixture);
  };
  const put = (): TestRequest => {
    http.match((request) => request.url === SETTINGS_URL && request.method === 'GET').forEach((request) => request.flush(held));
    return http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'PUT');
  };

  const chooseEngine = async (value: string): Promise<void> => {
    typeInto(engine(), value);
    await settle(fixture);
  };

  const answerSave = async (request: TestRequest, init: { status: number; statusText: string }, body: object | null = null): Promise<void> => {
    request.flush(body, init);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  describe('inside a frame', () => {
    it.each(['proof', 'own-page'])('opens the protected window for a change refused with "%s" and shows what the server holds', async (demand) => {
      const confirm = vi.fn(() => Promise.resolve());
      await create(LOCAL, READY, null, { confirm });
      fixture.componentRef.setInput('windowAt', 'home');
      await settle(fixture);

      await chooseEngine('None');
      put().flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': demand } });
      await settle(fixture);
      await Promise.resolve();
      await settle(fixture);
      http.match(SETTINGS_URL).forEach((request) => request.flush(LOCAL));
      http.match(STATUS_URL).forEach((request) => request.flush(READY));
      await settle(fixture);

      expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'speech-setting', ref: 'engine-None' });
      expect(engine().value).toBe('LocalStt');
      expect(errorText()).toBe('');
    });
  });

  describe('inside a frame, what names a cloud service or a download', () => {
    const framed = async (confirm: () => Promise<void>): Promise<void> => {
      await create({ ...LOCAL, cloudQuestions: [{ kind: 'recognition', service: 'OpenAI', host: 'api.openai.com' }] }, READY, null, { confirm });
      fixture.componentRef.setInput('windowAt', 'home');
      await settle(fixture);
    };

    it('agrees in the protected window and sends nothing itself', async () => {
      const confirm = vi.fn(() => Promise.resolve());
      await framed(confirm);

      field<HTMLButtonElement>('kc-speech-cloud-agree-recognition').click();
      await settle(fixture);
      await Promise.resolve();
      http.match(SETTINGS_URL).forEach((request) => request.flush(LOCAL));
      http.match(STATUS_URL).forEach((request) => request.flush(READY));

      expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'speech-setting', ref: 'agree-recognition' });
      http.expectNone('/api/speech/settings/cloud-consent');
    });
  });

  describe('a change the house wants proof for', () => {
    const REQUIRED = { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } };
    const proven = async (): Promise<void> => {
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await settle(fixture);
      typeInto(field<HTMLInputElement>('kc-step-up-password'), 'secret');
      field<HTMLButtonElement>('kc-step-up-submit').click();
      await settle(fixture);
      http.expectOne('/api/session/step-up').flush(null);
      await settle(fixture);
    };

    it('repeats the agreement to a cloud service once confirmed', async () => {
      await create({ ...LOCAL, managed: true, cloudQuestions: [{ kind: 'recognition', service: 'OpenAI', host: 'api.openai.com' }] });
      field<HTMLButtonElement>('kc-speech-cloud-agree-recognition').click();
      await settle(fixture);
      http.expectOne('/api/speech/settings/cloud-consent').flush(null, REQUIRED);
      await settle(fixture);

      await proven();

      const repeated = http.expectOne('/api/speech/settings/cloud-consent');
      expect(repeated.request.body).toEqual({ kind: 'recognition', service: 'OpenAI', host: 'api.openai.com' });
      expect(field('kc-step-up')).toBeNull();
      repeated.flush(null, NO_CONTENT);
      await settle(fixture);
      http.expectOne(SETTINGS_URL).flush(LOCAL);
      http.expectOne(STATUS_URL).flush(READY);
    });

    it('keeps the old cloud model until the proof, then sends the chosen one', async () => {
      await create();
      const model = field<HTMLSelectElement>('kc-speech-model');
      typeInto(model, 'cloud-groq');
      await settle(fixture);
      put().flush(null, REQUIRED);
      await settle(fixture);
      expect(model.value).toBe(LOCAL.recognitionModel);

      await proven();

      const repeated = put();
      expect(repeated.request.body).toEqual({ engine: 'LocalStt', recognitionModel: 'cloud-groq' });
      repeated.flush(null, NO_CONTENT);
      await settle(fixture);
      http.expectOne(SETTINGS_URL).flush(LOCAL);
      http.expectOne(STATUS_URL).flush(READY);
    });

    it('leaves the switch off and sends nothing more after Cancel', async () => {
      await create({ ...LOCAL, aiCorrection: false });
      const toggle = field<HTMLInputElement>('kc-speech-ai-correction');
      toggle.click();
      await settle(fixture);
      put().flush(null, REQUIRED);
      await settle(fixture);
      expect(toggle.checked).toBe(false);
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await settle(fixture);

      field<HTMLButtonElement>('kc-step-up-cancel').click();
      await settle(fixture);

      expect(field('kc-step-up')).toBeNull();
      expect(errorText()).toBe('');
    });
  });

  describe('settings of a linked app', () => {
    it('ask before a shared cloud service is used and send the agreement', async () => {
      await create({ ...LOCAL, managed: true, cloudQuestions: [{ kind: 'recognition', service: 'OpenAI', host: 'api.openai.com' }] });

      expect(textOf(field('kc-speech-cloud-recognition'))).toContain('OpenAI');
      expect(textOf(host.querySelector('#kc-speech-cloud-recognition .cloud-host'))).toContain('api.openai.com');
      field<HTMLButtonElement>('kc-speech-cloud-agree-recognition').click();
      await settle(fixture);

      const sent = http.expectOne('/api/speech/settings/cloud-consent');
      expect(sent.request.body).toEqual({ kind: 'recognition', service: 'OpenAI', host: 'api.openai.com' });
      await answerSave(sent, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, managed: true });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
      expect(field('kc-speech-cloud-recognition')).toBeNull();
    });

    it('show what the owner agreed to and take it back', async () => {
      const agreed = { kind: 'correction', service: 'Cloud', host: 'ai.example.com' } as const;
      await create({ ...LOCAL, managed: true, cloudAgreed: [agreed] });

      expect(textOf(host.querySelector('#kc-speech-agreed-correction .cloud-host'))).toContain('ai.example.com');
      field<HTMLButtonElement>('kc-speech-cloud-withdraw-correction').click();
      await settle(fixture);

      const sent = http.expectOne('/api/speech/settings/cloud-consent');
      expect([sent.request.method, sent.request.body]).toEqual(['DELETE', agreed]);
      await answerSave(sent, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, managed: true });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
    });

    it('offer to choose a cloud service where there is no local one and speech is off', async () => {
      await create({ ...LOCAL, engine: 'None', localModelsAvailable: false });

      field<HTMLButtonElement>('kc-speech-use-cloud-groq').click();
      await settle(fixture);

      const sent = put();
      expect(sent.request.body).toEqual({ engine: 'LocalStt', recognitionModel: 'cloud-groq' });
      await answerSave(sent, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, localModelsAvailable: false, recognitionModel: 'cloud-groq' });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
    });

    it('name the host of a cloud model where it is chosen, and send it with the choice', async () => {
      const cloudModelHosts = [{ model: 'cloud-groq', host: 'api.groq.example.com' }] as const;
      await create({ ...LOCAL, engine: 'None', localModelsAvailable: false, usableCloudModels: ['cloud-groq'], cloudModelHosts });
      expect(field('kc-speech-use-cloud-groq').textContent).toContain('api.groq.example.com');

      field<HTMLButtonElement>('kc-speech-use-cloud-groq').click();
      await settle(fixture);

      const sent = put();
      expect(sent.request.body).toEqual({ engine: 'LocalStt', recognitionModel: 'cloud-groq', recognitionHost: 'api.groq.example.com' });
      await answerSave(sent, { status: 409, statusText: 'Conflict' });
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, localModelsAvailable: false });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
      expect(host.querySelector('#kc-speech-error')?.textContent).toContain('is no longer the one shown');
    });

    it('name the host in the list of models and send it from there', async () => {
      await create({ ...LOCAL, usableCloudModels: ['cloud-groq'], cloudModelHosts: [{ model: 'cloud-groq', host: 'api.groq.example.com' }] });
      const select = field<HTMLSelectElement>('kc-speech-model');
      expect(select.querySelector('option[value="cloud-groq"]')?.textContent).toContain('api.groq.example.com');

      select.value = 'cloud-groq';
      select.dispatchEvent(new Event('change'));
      await settle(fixture);

      expect(put().request.body).toEqual({ engine: 'LocalStt', recognitionModel: 'cloud-groq', recognitionHost: 'api.groq.example.com' });
    });

    it('offer no second button beside an open question', async () => {
      const cloudQuestions = [{ kind: 'recognition', service: 'Groq', host: 'api.groq.example.com' }] as const;
      await create({ ...LOCAL, engine: 'None', localModelsAvailable: false, usableCloudModels: ['cloud-groq'], cloudQuestions });

      expect(field('kc-speech-cloud-recognition')).not.toBeNull();
      expect(field('kc-speech-choose-cloud')).toBeNull();
    });

    it('are shown read-only with the pause of the source', async () => {
      await create({ ...LOCAL, managed: true, pauseMs: 900 });

      const controls = Array.from(host.querySelectorAll<HTMLInputElement>('select, input'));
      expect(controls.length).toBeGreaterThan(0);
      expect(controls.every((control) => control.disabled)).toBe(true);
      expect(host.querySelector<HTMLInputElement>('#kc-speech-pause')?.value).toBe('900');
      expect(textOf(host.querySelector('#kc-speech-managed'))).toContain('linked app');
    });

    it('say that speech input is off when this device has no local service', async () => {
      await create({ ...LOCAL, engine: 'None', managed: true, localServiceMissing: true });

      expect(textOf(host.querySelector('#kc-speech-local-missing'))).toContain('off');
    });
  });

  describe('in an app that only holds the settings', () => {
    it('shows no status of a recognition that is not there', async () => {
      await create({ ...LOCAL, settingsOnly: true });

      expect(host.querySelector('#kc-speech-status')).toBeNull();
      expect(host.querySelector('#kc-speech-engine')).not.toBeNull();
    });
  });

  describe('a card older than the stored engine', () => {
    const SWITCHED_OFF: SpeechSettings = { ...LOCAL, engine: 'None' };
    const read = (): TestRequest => http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'GET');
    const change = async (id: string, value: string): Promise<void> => {
      const control = field<HTMLSelectElement | HTMLInputElement>(id);
      control.value = value;
      control.dispatchEvent(new Event('change'));
      await settle(fixture);
    };

    it.each([
      ['the model', () => change('kc-speech-model', 'ribbon-1-int8'), { recognitionModel: 'ribbon-1-int8' }],
      ['the AI correction', async () => field('kc-speech-ai-correction').click(), { aiCorrection: false }],
      ['the smoothing', async () => field('kc-speech-cleanup').click(), { cleanup: true }],
      ['the pause', () => change('kc-speech-pause', '1500'), { pauseMs: 1500 }],
    ])('sends the engine the server holds when only %s is changed', async (_, act, changed) => {
      await create();

      await act();
      read().flush(SWITCHED_OFF);

      expect(put().request.body).toEqual({ engine: 'None', ...changed });
    });

    it('sends a chosen engine without reading first', async () => {
      await create();

      await chooseEngine('None');

      http.expectNone((request) => request.url === SETTINGS_URL && request.method === 'GET');
      expect(put().request.body).toEqual({ engine: 'None' });
    });

    it('saves nothing, puts the control back and says so when the engine cannot be read', async () => {
      await create();

      field<HTMLInputElement>('kc-speech-ai-correction').click();
      read().flush(null, { status: 500, statusText: 'x' });
      await settle(fixture);

      http.expectNone((request) => request.method === 'PUT');
      expect(field<HTMLInputElement>('kc-speech-ai-correction').checked).toBe(true);
      expect(errorText()).not.toBe('');
    });

    it('hands the engine the server holds to the protected window', async () => {
      const confirm = vi.fn(() => Promise.resolve());
      await create({ ...LOCAL, cloudModelHosts: [{ model: 'cloud-groq', host: 'api.groq.example.com' }] }, READY, null, { confirm });
      fixture.componentRef.setInput('windowAt', 'home');
      await settle(fixture);

      await change('kc-speech-model', 'cloud-groq');
      read().flush(SWITCHED_OFF);
      await settle(fixture);
      await Promise.resolve();
      http.match(SETTINGS_URL).forEach((request) => request.flush(SWITCHED_OFF));
      http.match(STATUS_URL).forEach((request) => request.flush(READY));

      http.expectNone((request) => request.method === 'PUT');
      expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ ref: expect.stringContaining('model-None-') }));
    });
  });

  describe('the voice, where the app only holds the settings', () => {
    const HOLDS: SpeechSettings = { ...LOCAL, settingsOnly: true, replyVoice: 'supertonic:M2' };
    const voice = (): HTMLSelectElement => field<HTMLSelectElement>('kc-speech-voice');
    const chooseVoice = async (value: string): Promise<void> => {
      typeInto(voice(), value);
      await settle(fixture);
    };

    it('offers the ten voices with the stored one selected', async () => {
      await create(HOLDS);

      expect(voice().options).toHaveLength(10);
      expect(voice().value).toBe('supertonic:M2');
      expect(textOf(field('kc-speech-voice-generated'))).toBe('Computer-generated voice');
    });

    it('says that the other apps take the choice over, and the select is described by it', async () => {
      await create(HOLDS);

      expect(textOf(field('kc-speech-voice-shared-hint'))).toContain('Apps that get their settings from here');
      expect(voice().getAttribute('aria-describedby')).toContain('kc-speech-voice-shared-hint');
    });

    it.each([LOCAL, { ...HOLDS, engine: 'None' as const }])('is not there for %o', async (settings) => {
      await create(settings);

      expect(voice()).toBeNull();
    });

    it('saves the engine and the voice, and nothing else', async () => {
      await create(HOLDS);

      await chooseVoice('supertonic:F4');
      const request = put();

      expect(request.request.body).toEqual({ engine: 'LocalStt', replyVoice: 'supertonic:F4' });
      await answerSave(request, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...HOLDS, replyVoice: 'supertonic:F4' });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
      expect(voice().value).toBe('supertonic:F4');
    });

    it('keeps speech off that was switched off elsewhere when only the voice is changed', async () => {
      await create(HOLDS);

      await chooseVoice('supertonic:F4');
      http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'GET').flush({ ...HOLDS, engine: 'None' });

      expect(put().request.body).toEqual({ engine: 'None', replyVoice: 'supertonic:F4' });
    });

    it('puts the stored voice back on a refusal', async () => {
      await create(HOLDS);

      await chooseVoice('supertonic:F4');
      await answerSave(put(), { status: 500, statusText: 'x' });

      expect(voice().value).toBe('supertonic:M2');
      expect(errorText()).not.toBe('');
    });

    it('hands the voice to the protected window when the change is refused inside a frame', async () => {
      const confirm = vi.fn(() => Promise.resolve());
      await create(HOLDS, READY, null, { confirm });
      fixture.componentRef.setInput('windowAt', 'home');
      await settle(fixture);

      await chooseVoice('supertonic:F4');
      put().flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
      await settle(fixture);
      await Promise.resolve();
      http.match(SETTINGS_URL).forEach((request) => request.flush(HOLDS));
      http.match(STATUS_URL).forEach((request) => request.flush(READY));

      expect(confirm).toHaveBeenCalledWith({
        at: 'home',
        kind: 'speech-setting',
        ref: 'voice-c3VwZXJ0b25pYzpGNA',
      });
    });

    it('is disabled while the settings come from a linked app', async () => {
      await create({ ...HOLDS, managed: true });

      expect(voice().disabled).toBe(true);
    });
  });

  describe('models the speech service does not have', () => {
    const INSTALL_URL = '/api/speech/models/install';
    const VOICE = {
      id: 'supertonic-3-int8',
      sizeBytes: 128_774_318,
      source: 'github.com/k2-fsa/sherpa-onnx',
      licence: 'BigScience OpenRAIL-M (Supertone)',
      state: 'Missing',
      failure: null,
    } as const;
    const RECOGNITION = { ...VOICE, id: 'parakeet-tdt-0.6b-v3-int8', sizeBytes: 487_638_082, source: 'https://github.com/HeribertG/Klacks.Stt/releases/tag/speech-model-parakeet-tdt-0.6b-v3-int8-r1', licence: 'CC-BY-4.0 (NVIDIA)' } as const;
    const missing = (...missingModels: NonNullable<SpeechStatus['missingModels']>): SpeechStatus => ({ ...READY, chosenModel: 'NotInstalled', missingModels });
    const install = (): HTMLButtonElement => field<HTMLButtonElement>('kc-speech-models-install');
    const rowText = (id: string): string => textOf(host.querySelector<HTMLElement>(`[id="kc-speech-model-${id}"]`) as HTMLElement);

    it('shows nothing while every model is there', async () => {
      await create();

      expect(field('kc-speech-models')).toBeNull();
    });

    it('names each missing model with size, source and licence and asks before anything is loaded', async () => {
      await create(LOCAL, missing(RECOGNITION, VOICE));

      expect(rowText(VOICE.id)).toContain('129 MB from github.com/k2-fsa/sherpa-onnx');
      expect(rowText(RECOGNITION.id)).toContain('CC-BY-4.0 (NVIDIA)');
      expect(textOf(install())).toBe('Load models (616 MB)');
    });

    it('asks for exactly the models shown, then says they are loading without a toast', async () => {
      await create(LOCAL, missing(RECOGNITION, VOICE));

      install().click();
      await settle(fixture);
      const request = http.expectOne(INSTALL_URL);
      expect(request.request.body).toEqual({ modelIds: [RECOGNITION.id, VOICE.id] });
      request.flush(null, { status: 202, statusText: 'Accepted' });
      await settle(fixture);
      http.expectOne(SETTINGS_URL).flush(LOCAL);
      http.expectOne(STATUS_URL).flush(missing({ ...RECOGNITION, state: 'Installing' }, { ...VOICE, state: 'Installing' }));
      await settle(fixture);

      expect(textOf(field('kc-speech-models'))).toContain('Loading');
      expect(install()).toBeNull();
      expect(notifier.success).not.toHaveBeenCalled();
    });

    it('names a checksum or download failure and offers another attempt', async () => {
      await create(LOCAL, missing({ ...RECOGNITION, state: 'Failed', failure: 'ServiceError' }));

      expect(rowText(RECOGNITION.id)).toContain('checksum');
      expect(install()).not.toBeNull();
    });
  });

  describe('the card', () => {
    it('has the title, one sentence on privacy and no browser engine', async () => {
      await create();

      expect(textOf(host.querySelector('h3#kc-speech-title'))).toBe('Speech recognition');
      expect(textOf(field('kc-speech-privacy'))).toBe(
        'TestApp sends a recording only to Klacks.Stt on this computer, unless you choose a cloud provider under «Model»: then it goes there. The TestApp start script starts Klacks.Stt and tells TestApp where it runs: you never enter an address or a key. Klacks.Stt is not part of TestApp and has to be installed once separately. Changes are saved at once.',
      );
      const options = Array.from(engine().options);
      expect(options.map((option) => [option.value, textOf(option)])).toEqual([
        ['None', 'Off'],
        ['LocalStt', 'On'],
      ]);
      expect(engine().value).toBe('LocalStt');
    });

    it('has no form, no save button, no address and no key field', async () => {
      await create();

      expect(host.querySelector('form')).toBeNull();
      expect(host.querySelector('button[type="submit"]')).toBeNull();
      expect(field('kc-speech-save')).toBeNull();
      expect(field('kc-speech-address')).toBeNull();
      expect(field('kc-speech-key')).toBeNull();
      expect(host.querySelector('input[type="url"], input[type="password"], app-password-input')).toBeNull();
    });

    it('shows that speech is off when that is stored', async () => {
      await create({ ...LOCAL, engine: 'None' });

      expect(engine().value).toBe('None');
    });

    it('the command to ask again is an icon with a tooltip and an accessible name', async () => {
      await create();

      const button = field<HTMLButtonElement>('kc-speech-status-refresh');
      expect(button.getAttribute('aria-label')).toBe('Check again');
      expect(button.getAttribute('title')).toBe('Check again');
      expect(button.querySelector('fa-icon')).not.toBeNull();
      expect(textOf(button)).toBe('');
    });
  });

  describe('the state of Klacks.Stt', () => {
    it.each([
      [{ engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready' }, 'The speech service answers.'],
      [{ engine: 'None', ready: false, reason: 'NotConfigured', chosenModel: 'Ready' }, 'Speech recognition is switched off.'],
      [
        { engine: 'LocalStt', ready: false, reason: 'Unreachable', chosenModel: 'Ready' },
        'Speech recognition on this computer is not running. Start TestApp with its start script, which starts it too.',
      ],
      [{ engine: 'LocalStt', ready: false, reason: 'Refused', chosenModel: 'Ready' }, 'The speech service refused the request.'],
    ])('shows an icon and the text for the status %j', async (status, text) => {
      await create(LOCAL, status as SpeechStatus);

      expect(textOf(field('kc-speech-status'))).toBe(text);
      expect(field('kc-speech-status').querySelector('fa-icon')).not.toBeNull();
    });

    it('never shows an address', async () => {
      await create(LOCAL, { engine: 'LocalStt', ready: false, reason: 'Unreachable', chosenModel: 'Ready' });

      expect(host.textContent ?? '').not.toMatch(/https?:\/\/|127\.0\.0\.1|localhost/);
    });

    it('asks only the status again with the refresh icon, with a live region', async () => {
      await create();
      expect(field('kc-speech-status').getAttribute('role')).toBe('status');

      field<HTMLButtonElement>('kc-speech-status-refresh').click();
      await settle(fixture);

      expect(textOf(field('kc-speech-status'))).toBe('Loading …');
      http.expectNone(SETTINGS_URL);
      http.expectOne(STATUS_URL).flush({ engine: 'LocalStt', ready: false, reason: 'Unreachable', chosenModel: 'Ready' });
      await settle(fixture);
      expect(textOf(field('kc-speech-status'))).toContain('is not running');
    });

    it('names a failed status request', async () => {
      await create();

      field<HTMLButtonElement>('kc-speech-status-refresh').click();
      http.expectOne(STATUS_URL).error(new ProgressEvent('error'));
      await settle(fixture);

      expect(textOf(field('kc-speech-status'))).toContain('TestApp does not answer');
    });
  });

  describe('when the settings do not load', () => {
    it('shows the error with an icon command to load again, and no engine', async () => {
      await create(null);

      expect(textOf(field('kc-speech-load-error'))).toBe('That did not work. Please try again.');
      expect(field('kc-speech-engine')).toBeNull();
      expect(field<HTMLButtonElement>('kc-speech-reload').getAttribute('aria-label')).toBe('Load again');

      field<HTMLButtonElement>('kc-speech-reload').click();
      http.expectOne(SETTINGS_URL).flush(LOCAL);
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);

      expect(field('kc-speech-load-error')).toBeNull();
      expect(field('kc-speech-engine')).not.toBeNull();
    });
  });

  describe('autosave of the engine', () => {
    it('card_saves_without_toast_when_the_notifier_has_no_success', async () => {
      const errorOnly: KcNotifier = { error: vi.fn() };
      await create(LOCAL, READY, errorOnly);

      await chooseEngine('None');
      await answerSave(put(), NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, engine: 'None' });
      http.expectOne(STATUS_URL).flush({ engine: 'None', ready: false, reason: 'NotConfigured', chosenModel: 'Ready' });
      await settle(fixture);

      expect(errorText()).toBe('');
      expect(engine().value).toBe('None');
      expect(errorOnly.error).not.toHaveBeenCalled();
    });

    it('saves the engine as soon as it is chosen, busy while it runs, then shows a toast and loads the settings and the state again', async () => {
      await create();

      await chooseEngine('None');

      const request = put();
      expect(request.request.body).toEqual({ engine: 'None' });
      expect(engine().disabled).toBe(true);
      expect(engine().getAttribute('aria-busy')).toBe('true');

      await answerSave(request, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, engine: 'None' });
      http.expectOne(STATUS_URL).flush({ engine: 'None', ready: false, reason: 'NotConfigured', chosenModel: 'Ready' });
      await settle(fixture);

      expect(engine().disabled).toBe(false);
      expect(engine().getAttribute('aria-busy')).toBe('false');
      expect(engine().value).toBe('None');
      expect(errorText()).toBe('');
      expect(notifier.success).toHaveBeenCalledExactlyOnceWith('common.saved');
    });

    it('sends nothing when the stored engine is chosen again', async () => {
      await create();

      await chooseEngine('LocalStt');

      http.expectNone((request) => request.method === 'PUT');
    });
  });

  describe('a refused save', () => {
    const problem = (name: string): object => ({ errors: { [name]: ['The input was not valid.'] } });
    const refuse = async (status: number, body: object | null = null): Promise<void> => {
      await create();
      await chooseEngine('None');
      await answerSave(put(), { status, statusText: 'x' }, body);
    };

    it.each([
      ['Engine', 'TestApp does not accept this engine. Choose it again.'],
      ['$.engine', 'TestApp does not accept this engine. Choose it again.'],
      ['Other', 'TestApp does not accept this entry. Choose it again.'],
    ])('names the text of the 400 field %s', async (name, text) => {
      await refuse(400, problem(name));

      expect(errorText()).toBe(text);
    });

    it('names a body that is too large', async () => {
      await refuse(413);

      expect(errorText()).toBe('The entries are too large.');
    });

    it('uses the generic text for another status', async () => {
      await refuse(500);

      expect(errorText()).toBe('That did not work. Please try again.');
    });

    it('says "TestApp does not answer" when the API is not reachable', async () => {
      await create();
      await chooseEngine('None');

      put().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(errorText()).toContain('TestApp does not answer');
    });

    it('says nothing for an error the app handles itself, shows no toast and puts the stored engine back', async () => {
      TestBed.overrideProvider(KC_ERROR_HANDLED_BY_APP, { useValue: handledByTestApp });
      await create();
      await chooseEngine('None');
      await answerSave(put(), APP_HANDLED_STATUS, APP_HANDLED_BODY);

      expect(errorText()).toBe('');
      expect(notifier.success).not.toHaveBeenCalled();
      expect(engine().value).toBe('LocalStt');
    });

    it('says nothing for a 401 and shows no toast', async () => {
      await refuse(401);

      expect(errorText()).toBe('');
      expect(notifier.success).not.toHaveBeenCalled();
    });

    it('puts the stored engine back, loads nothing again, and a later save clears the text', async () => {
      await refuse(500);

      expect(engine().value).toBe('LocalStt');
      expect(engine().disabled).toBe(false);
      http.expectNone(SETTINGS_URL);
      http.expectNone(STATUS_URL);

      await chooseEngine('None');
      await answerSave(put(), NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, engine: 'None' });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);

      expect(errorText()).toBe('');
    });
  });

  describe('the choice of the recognition model', () => {
    const model = (): HTMLSelectElement => field<HTMLSelectElement>('kc-speech-model');
    const hint = (): string => textOf(field('kc-speech-model-state'));
    const RIBBON: SpeechSettings = { ...LOCAL, recognitionModel: 'ribbon-1-int8' };

    const chooseModel = async (value: string): Promise<void> => {
      typeInto(model(), value);
      await settle(fixture);
    };

    it('offers the local models by what they do and the cloud models by provider, only with a key, and shows the stored one', async () => {
      await create(RIBBON);

      expect(textOf(host.querySelector('label[for="kc-speech-model"]'))).toBe('Model');
      expect(Array.from(model().options).map((option) => [option.value, textOf(option), option.disabled])).toEqual([
        ['parakeet-tdt-0.6b-v3-int8', 'Parakeet (numbers as digits)', false],
        ['ribbon-1-int8', 'Ribbon 1 (numbers as words)', false],
        ['cloud-openai', 'OpenAI (GPT Transcribe) – no key', true],
        ['cloud-mistral', 'Mistral (Voxtral Mini Transcribe 3) – no key', true],
        ['cloud-groq', 'Groq (Whisper Large v3)', false],
      ]);
      expect(field('kc-speech-model-cloud-warning')).toBeNull();
      expect(model().value).toBe('ribbon-1-int8');
      expect(textOf(field('kc-speech-model-hint'))).toContain('your recording goes to the provider');
      expect(hint()).toBe('');
    });

    it('warns as long as a cloud model is chosen that the recording leaves the house', async () => {
      await create({ ...LOCAL, recognitionModel: 'cloud-groq' }, { ...READY, chosenModel: 'NotNeeded' });

      expect(model().value).toBe('cloud-groq');
      expect(textOf(field('kc-speech-model-cloud-warning'))).toContain('Your voice leaves your own server');
      expect(textOf(field('kc-speech-status'))).toContain('cloud model is set up');
      expect(hint()).toBe('');
    });

    it('card_shows_cloud_models_disabled_with_no_key_when_usableCloudModels_is_empty', async () => {
      await create({ ...LOCAL, usableCloudModels: [] });

      const cloud = Array.from(model().options).filter((option) => option.value.startsWith('cloud-'));
      expect(cloud.map((option) => [textOf(option), option.disabled])).toEqual([
        ['OpenAI (GPT Transcribe) – no key', true],
        ['Mistral (Voxtral Mini Transcribe 3) – no key', true],
        ['Groq (Whisper Large v3) – no key', true],
      ]);
    });

    it('card_offers_only_cloud_models_when_the_app_has_no_local_service', async () => {
      await create(
        { ...LOCAL, recognitionModel: 'cloud-groq', localModelsAvailable: false, spokenReplies: false },
        { ...READY, chosenModel: 'NotNeeded' },
      );

      expect(Array.from(model().options).map((option) => option.value)).toEqual(['cloud-openai', 'cloud-mistral', 'cloud-groq']);
      expect(host.querySelectorAll('#kc-speech-model optgroup')).toHaveLength(1);
      expect(model().value).toBe('cloud-groq');
      expect(textOf(field('kc-speech-status'))).toContain('cloud model is set up');
      expect(textOf(field('kc-speech-status'))).not.toContain('not running');
    });

    it('is not there while speech is switched off', async () => {
      await create({ ...LOCAL, engine: 'None' });

      expect(field('kc-speech-model')).toBeNull();
    });

    it('saves the model at once with the stored engine and says that Parakeet stands in until it is loaded', async () => {
      await create();

      await chooseModel('ribbon-1-int8');

      const request = put();
      expect(request.request.body).toEqual({ engine: 'LocalStt', recognitionModel: 'ribbon-1-int8' });
      expect(model().disabled).toBe(true);

      await answerSave(request, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush(RIBBON);
      http.expectOne(STATUS_URL).flush({ ...READY, chosenModel: 'Installing' });
      await settle(fixture);

      expect(model().value).toBe('ribbon-1-int8');
      expect(hint()).toContain('Until it is there, TestApp listens with Parakeet.');
      expect(notifier.success).toHaveBeenCalledExactlyOnceWith('common.saved');
    });

    it('sends nothing when the stored model is chosen again', async () => {
      await create();

      await chooseModel('parakeet-tdt-0.6b-v3-int8');

      http.expectNone((request) => request.method === 'PUT');
    });

    it('puts the stored model back after a refusal and names it', async () => {
      await create();

      await chooseModel('ribbon-1-int8');
      await answerSave(put(), { status: 400, statusText: 'x' }, { errors: { RecognitionModel: ['The input was not valid.'] } });

      expect(model().value).toBe('parakeet-tdt-0.6b-v3-int8');
      expect(errorText()).toBe('TestApp does not accept this model. Choose it again.');
      http.expectNone(SETTINGS_URL);
    });
  });

  describe('the switch of the AI correction', () => {
    const aiSwitch = (): HTMLInputElement => field<HTMLInputElement>('kc-speech-ai-correction');

    it('shows the switch with its label and the hint on what goes to the model', async () => {
      await create();

      expect(aiSwitch().getAttribute('role')).toBe('switch');
      expect(aiSwitch().checked).toBe(true);
      expect(textOf(host.querySelector('label[for="kc-speech-ai-correction"]'))).toBe('AI correction after the recording');
      expect(aiSwitch().getAttribute('aria-describedby')).toBe('kc-speech-ai-correction-hint kc-speech-error');
      expect(textOf(field('kc-speech-ai-correction-hint'))).toContain('never the recording');
    });

    it('shows the stored value off', async () => {
      await create({ ...LOCAL, aiCorrection: false });

      expect(aiSwitch().checked).toBe(false);
    });

    it('saves the switch at once with the stored engine, busy while it runs, then shows a toast', async () => {
      await create();

      aiSwitch().click();
      await settle(fixture);

      const request = put();
      expect(request.request.body).toEqual({ engine: 'LocalStt', aiCorrection: false });
      expect(aiSwitch().disabled).toBe(true);
      expect(engine().disabled).toBe(true);

      await answerSave(request, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, aiCorrection: false });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);

      expect(aiSwitch().disabled).toBe(false);
      expect(aiSwitch().checked).toBe(false);
      expect(notifier.success).toHaveBeenCalledExactlyOnceWith('common.saved');
    });

    it('puts the switch back after a refusal and names it', async () => {
      await create();

      aiSwitch().click();
      await settle(fixture);
      await answerSave(put(), { status: 500, statusText: 'x' });

      expect(aiSwitch().checked).toBe(true);
      expect(errorText()).toBe('That did not work. Please try again.');
      http.expectNone(SETTINGS_URL);
    });
  });

  describe('with the merged post-processing of the app', () => {
    const MERGED: SpeechSettings = { ...LOCAL, postProcessMerged: true };

    it('names one switch for smoothing and correction and says plainly that without a model the text stays as recognised', async () => {
      await create(MERGED);

      expect(textOf(host.querySelector('label[for="kc-speech-ai-correction"]'))).toBe('Smooth and correct with AI after the recording');
      expect(field('kc-speech-ai-correction').getAttribute('aria-describedby')).toBe(
        'kc-speech-post-process-note kc-speech-ai-correction-hint kc-speech-error',
      );
      expect(textOf(field('kc-speech-post-process-note'))).toBe(
        'Without a model chosen for the task "Post-process speech input" in the AI settings, the text stays as recognised: no smoothing, no correction.',
      );
    });

    it('shows no switch of the local smoothing', async () => {
      await create(MERGED);

      expect(field('kc-speech-cleanup')).toBeNull();
    });

    it('keeps the separate switches and no note without it', async () => {
      await create();

      expect(field('kc-speech-cleanup')).not.toBeNull();
      expect(field('kc-speech-post-process-note')).toBeNull();
    });
  });

  describe('the switch of the local smoothing', () => {
    const cleanupSwitch = (): HTMLInputElement => field<HTMLInputElement>('kc-speech-cleanup');
    const cleanupState = (): string => textOf(field('kc-speech-cleanup-state'));

    it('shows the switch off by default with its label and the hint on what it protects', async () => {
      await create();

      expect(cleanupSwitch().getAttribute('role')).toBe('switch');
      expect(cleanupSwitch().checked).toBe(false);
      expect(cleanupSwitch().disabled).toBe(false);
      expect(textOf(host.querySelector('label[for="kc-speech-cleanup"]'))).toBe('Smooth dictation (local)');
      expect(cleanupSwitch().getAttribute('aria-describedby')).toBe('kc-speech-cleanup-hint kc-speech-cleanup-state kc-speech-error');
      expect(textOf(field('kc-speech-cleanup-hint'))).toContain('Numbers, negations and names are protected');
      expect(cleanupState()).toBe('');
    });

    it('is disabled with a note while no local service is set up, and saves nothing', async () => {
      await create({ ...LOCAL, cleanupService: 'NotConfigured' });

      expect(cleanupSwitch().disabled).toBe(true);
      expect(cleanupState()).toBe(
        'No local smoothing service is set up. Its address is entered in the server configuration (TestApp:Speech:CleanupUrl).',
      );
      cleanupSwitch().click();
      await settle(fixture);
      http.expectNone((request) => request.method === 'PUT');
    });

    it('can still be switched off when it is on and the service is no longer set up', async () => {
      await create({ ...LOCAL, cleanup: true, cleanupService: 'NotConfigured' });

      expect(cleanupSwitch().disabled).toBe(false);
      cleanupSwitch().click();
      await settle(fixture);

      const request = put();
      expect(request.request.body).toEqual({ engine: 'LocalStt', cleanup: false });
      await answerSave(request, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, cleanupService: 'NotConfigured' });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
      expect(cleanupSwitch().disabled).toBe(true);
    });

    it('says when the service does not answer and stays switchable', async () => {
      await create({ ...LOCAL, cleanup: true, cleanupService: 'Unreachable' });

      expect(cleanupSwitch().checked).toBe(true);
      expect(cleanupSwitch().disabled).toBe(false);
      expect(cleanupState()).toContain('is not answering right now');
    });

    it('shows the hint about slowness and keeps the switch as stored', async () => {
      await create({ ...LOCAL, cleanup: true, cleanupOftenSlow: true });

      expect(cleanupSwitch().checked).toBe(true);
      expect(cleanupState()).toBe('Smoothing was often too slow recently, the raw text was kept.');
    });

    it('saves the switch at once with the stored engine, busy while it runs, then shows a toast', async () => {
      await create();

      cleanupSwitch().click();
      await settle(fixture);

      const request = put();
      expect(request.request.body).toEqual({ engine: 'LocalStt', cleanup: true });
      expect(cleanupSwitch().disabled).toBe(true);
      expect(field<HTMLInputElement>('kc-speech-ai-correction').disabled).toBe(true);

      await answerSave(request, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, cleanup: true });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);

      expect(cleanupSwitch().disabled).toBe(false);
      expect(cleanupSwitch().checked).toBe(true);
      expect(notifier.success).toHaveBeenCalledExactlyOnceWith('common.saved');
    });

    it('puts the switch back after a refusal and names it', async () => {
      await create();

      cleanupSwitch().click();
      await settle(fixture);
      await answerSave(put(), { status: 500, statusText: 'x' });

      expect(cleanupSwitch().checked).toBe(false);
      expect(errorText()).toBe('That did not work. Please try again.');
    });
  });

  describe('speech pause', () => {
    beforeEach(() => globalThis.localStorage.clear());
    afterEach(() => globalThis.localStorage.clear());

    it('shows the slider at 1000 ms by default, from 500 to 3000 in steps of 100, with the hint', async () => {
      await create();

      const slider = field<HTMLInputElement>('kc-speech-pause');
      expect(slider.type).toBe('range');
      expect([slider.min, slider.max, slider.step, slider.value]).toEqual(['500', '3000', '100', '1000']);
      expect(textOf(field('kc-speech-pause-value'))).toBe('1000 ms');
      expect(textOf(field('kc-speech-pause-hint'))).toContain('this browser only');
    });

    it('stores the pause in this browser and at the server when the slider is let go', async () => {
      await create();
      const slider = field<HTMLInputElement>('kc-speech-pause');

      slider.value = '1800';
      slider.dispatchEvent(new Event('input'));
      await settle(fixture);
      expect(textOf(field('kc-speech-pause-value'))).toBe('1800 ms');
      expect(globalThis.localStorage.getItem('test.speech-pause-ms')).toBeNull();

      slider.dispatchEvent(new Event('change'));
      await settle(fixture);

      expect(globalThis.localStorage.getItem('test.speech-pause-ms')).toBeNull();
      await answerRead();
      const request = http.expectOne({ method: 'PUT', url: SETTINGS_URL });
      expect(request.request.body).toEqual({ engine: 'LocalStt', pauseMs: 1800 });
      request.flush(null, NO_CONTENT);
      expect(globalThis.localStorage.getItem('test.speech-pause-ms')).toBe('1800');
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, pauseMs: 1800 });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
    });

    it('keeps the old pause, in the slider and in this browser, when the server refuses', async () => {
      await create();
      const slider = field<HTMLInputElement>('kc-speech-pause');

      slider.value = '1800';
      slider.dispatchEvent(new Event('input'));
      await settle(fixture);
      slider.dispatchEvent(new Event('change'));
      await settle(fixture);
      await answerSave(put(), { status: 500, statusText: 'x' });

      expect(slider.value).toBe('1000');
      expect(textOf(field('kc-speech-pause-value'))).toBe('1000 ms');
      expect(globalThis.localStorage.getItem('test.speech-pause-ms')).toBeNull();
      expect(errorText()).toBe('That did not work. Please try again.');
      expect(notifier.success).not.toHaveBeenCalled();
    });

    it('starts from the pause stored in this browser', async () => {
      globalThis.localStorage.setItem('test.speech-pause-ms', '2500');

      await create();

      expect(field<HTMLInputElement>('kc-speech-pause').value).toBe('2500');
    });
  });

  describe('news from a linked app', () => {
    it('asks again without replacing the shown state by "Loading"', async () => {
      await create();
      const shown = textOf(field('kc-speech-status'));
      const linked = TestBed.inject(KcLinkedRefreshService);
      linked.register(() => of(null));

      linked.request();
      await settle(fixture);

      expect(textOf(field('kc-speech-status'))).toBe(shown);
      http.expectOne(SETTINGS_URL).flush(LOCAL);
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
    });
  });

  describe('where the app says how the smoothing service is set up', () => {
    const state = (): string => textOf(field('kc-speech-cleanup-state'));

    it('folds it below the sentence that none is set up', async () => {
      await create({ ...LOCAL, cleanupService: 'NotConfigured' });
      TestBed.inject(TranslateService).setTranslation('en', { 'settings.speech.cleanup.not-configured-details': 'Set TestApp:Speech:CleanupUrl.' }, true);
      await settle(fixture);

      const details = host.querySelector('#kc-speech-cleanup-state details') as HTMLDetailsElement;
      expect(details.open).toBe(false);
      expect(textOf(details.querySelector('summary'))).toBe('Details');
      expect(textOf(details.querySelector('p'))).toBe('Set TestApp:Speech:CleanupUrl.');
      expect(state()).toContain('No local smoothing service is set up.');
    });

    it('shows no fold for an app that has nothing to add', async () => {
      await create({ ...LOCAL, cleanupService: 'NotConfigured' });

      expect(host.querySelector('#kc-speech-cleanup-state details')).toBeNull();
    });
  });
});
