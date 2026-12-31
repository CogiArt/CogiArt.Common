// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcLinkedRefreshService } from '../../core/linked/kc-linked-refresh.service';
import { of } from 'rxjs';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import type { Mock } from 'vitest';
import { NEVER } from 'rxjs';
import { KC_ERROR_HANDLED_BY_APP, KC_WAIT, KcNotifier } from '../../core';
import { SpeechSettings } from '../shared/speech-settings.interface';
import { VoiceStatus } from '../shared/voice-status.interface';
import { FakeAudioContext, installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { MicrophoneAccessService } from '../media/microphone-access.service';
import { SpeechVoiceCardComponent } from './speech-voice-card.component';
import { APP_HANDLED_BODY, APP_HANDLED_STATUS, handledByTestApp } from '../../testing/handled-by-app.testing';

const SETTINGS_URL = '/api/speech/settings';
const REPLIES_URL = '/api/speech/voice/spoken-replies';
const VOICE_URL = '/api/speech/voice';
const SYNTHESIZE_URL = '/api/speech/synthesize';
const STORED: SpeechSettings = {
  engine: 'LocalStt',
  spokenReplies: true,
  replyVoice: 'supertonic:F1',
  aiCorrection: true,
  cleanup: false,
  cleanupService: 'NotConfigured',
  cleanupOftenSlow: false,
  recognitionModel: 'parakeet-tdt-0.6b-v3-int8',
  usableCloudModels: [],
};
const READY: VoiceStatus = { ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' };
const BARGE_IN_KEY = 'test.barge-in';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('SpeechVoiceCardComponent', () => {
  let fixture: ComponentFixture<SpeechVoiceCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> };

  const create = async (settings: SpeechSettings = STORED, voice: VoiceStatus = READY, appNotifier: KcNotifier | null = null): Promise<void> => {
    installAudio();
    notifier = { error: vi.fn<(textKey: string) => void>(), success: vi.fn<(textKey: string) => void>() };
    TestBed.configureTestingModule({
      imports: [SpeechVoiceCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig({ notifier: appNotifier ?? notifier }),
        kcTestTranslation(),
        { provide: KC_WAIT, useValue: () => NEVER },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SpeechVoiceCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne(SETTINGS_URL).flush(settings);
    http.expectOne(VOICE_URL).flush(voice);
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const toasts = (): string[] => notifier.success.mock.calls.map(([key]) => key);
  const reload = async (settings: SpeechSettings = STORED, voice: VoiceStatus = READY): Promise<void> => {
    http.expectOne(SETTINGS_URL).flush(settings);
    http.expectOne(VOICE_URL).flush(voice);
    await settle(fixture);
  };

  // A change of the voice reads the stored settings first, for the engine the save has to name.
  const savedVoice = (): TestRequest => {
    http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'GET').flush(STORED);
    return http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'PUT');
  };

  afterEach(() => {
    http.verify();
    removeAudio();
    TestBed.resetTestingModule();
  });

  it('has the title, the sentence on where the text goes, the switch on by default and the label of the computer-generated voice', async () => {
    await create();

    expect(textOf(host.querySelector('h3#kc-voice-title'))).toBe('Speech output');
    expect(textOf(field('kc-voice-privacy'))).toContain('never to the AI provider and never to a cloud service');
    expect(field<HTMLInputElement>('kc-voice-replies').checked).toBe(true);
    expect(field<HTMLInputElement>('kc-voice-replies').getAttribute('role')).toBe('switch');
    expect(textOf(field('kc-voice-replies-hint'))).toContain('On by default');
    expect(textOf(field('kc-voice-generated'))).toBe('Computer-generated voice');
  });

  it('offers the ten voices and has the stored one chosen', async () => {
    await create({ ...STORED, replyVoice: 'supertonic:M3' });

    const select = field<HTMLSelectElement>('kc-voice-select');
    expect(Array.from(select.options).map((option) => option.value)).toEqual([
      'supertonic:F1', 'supertonic:F2', 'supertonic:F3', 'supertonic:F4', 'supertonic:F5',
      'supertonic:M1', 'supertonic:M2', 'supertonic:M3', 'supertonic:M4', 'supertonic:M5',
    ]);
    expect(textOf(select.options[0])).toBe('Voice F1 (female)');
    expect(textOf(select.options[9])).toBe('Voice M5 (male)');
    expect(select.value).toBe('supertonic:M3');
  });

  it('commands are icons with a tooltip and an accessible name: check again, sample', async () => {
    await create();

    for (const [id, name] of [
      ['kc-voice-status-refresh', 'Check the voice again'],
      ['kc-voice-sample', 'Listen to a sample'],
    ]) {
      const button = field<HTMLButtonElement>(id);
      expect(button.getAttribute('aria-label')).toBe(name);
      expect(button.getAttribute('title')).toBe(name);
      expect(button.querySelector('fa-icon')).not.toBeNull();
      expect(textOf(button)).toBe('');
    }
  });

  it('keeps the voice read-only but the switch of this device usable while the settings come from a linked app', async () => {
    await create({ ...STORED, managed: true });

    expect(host.querySelector<HTMLInputElement>('#kc-voice-replies')?.disabled).toBe(false);
    expect(host.querySelector<HTMLSelectElement>('#kc-voice-select')?.disabled).toBe(true);
    expect(textOf(host.querySelector('#kc-voice-managed'))).toContain('linked app');
  });

  describe('the note on where the voice is chosen', () => {
    const inFrame = (): void => {
      TestBed.overrideProvider(KC_FRAME_OUTSIDE, { useValue: {} });
    };

    it('points to the shared settings and offers no link when managed inside a frame', async () => {
      inFrame();
      await create({ ...STORED, managed: true });

      expect(textOf(field('kc-voice-managed'))).toContain('shared settings');
      expect(host.querySelector('kc-linked-source-link')).toBeNull();
    });

    it('names the linked app and keeps the link when managed without a frame', async () => {
      await create({ ...STORED, managed: true });

      expect(textOf(field('kc-voice-managed'))).toContain('linked app');
      expect(host.querySelector('kc-linked-source-link')).not.toBeNull();
    });

    it('is not there inside a frame when the settings are not managed', async () => {
      inFrame();
      await create();

      expect(field('kc-voice-managed')).toBeNull();
      expect(field<HTMLSelectElement>('kc-voice-select').disabled).toBe(false);
    });
  });

  describe('the state of the voice', () => {
    it.each([
      [READY, 'The voice is ready.', false],
      [{ ...READY, ready: false, reason: 'VoiceNotInstalled' }, 'The voice is not installed yet. TestApp loads the speech models automatically at the start.', true],
      [
        { ...READY, ready: false, reason: 'ModelsInstalling', models: 'Installing' as const },
        'Speech models are being loaded … This takes a few minutes.',
        true,
      ],
      [
        { ...READY, ready: false, reason: 'ModelsInstallRetrying', models: 'FailedWillRetry' as const },
        'The speech models are not there yet: the speech service does not answer, or loading did not work. TestApp looks again by itself.',
        true,
      ],
      [{ ...READY, ready: false, reason: 'NotConfigured' }, 'Speech output is switched off. Switch «Speech» on under speech recognition.', true],
      [{ ...READY, ready: false, reason: 'Unreachable' }, 'Speech output is not running: the speech service of TestApp does not answer. When started from the source code, the start script starts it too, if it is set up on that computer.', true],
      [{ ...READY, ready: false, reason: 'Refused' }, 'The speech service refused.', true],
    ])('shows %j as "%s" and the sample icon is off: %s', async (voice, text, off) => {
      await create(STORED, voice);

      expect(textOf(field('kc-voice-status'))).toBe(text);
      expect(field<HTMLButtonElement>('kc-voice-sample').disabled).toBe(off);
    });

    it('asks both again with the refresh icon', async () => {
      await create();

      field<HTMLButtonElement>('kc-voice-status-refresh').click();
      await settle(fixture);

      await reload(STORED, { ...READY, ready: false, reason: 'Unreachable' });
      expect(textOf(field('kc-voice-status'))).toBe('Speech output is not running: the speech service of TestApp does not answer. When started from the source code, the start script starts it too, if it is set up on that computer.');
    });
  });

  describe('the switch', () => {
    it('is saved at once on its own, then both are read again and a toast says so', async () => {
      await create();

      const input = field<HTMLInputElement>('kc-voice-replies');
      input.checked = false;
      input.dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);

      const put = http.expectOne((request) => request.url === REPLIES_URL && request.method === 'PUT');
      expect(put.request.body).toEqual({ spokenReplies: false });
      put.flush(null, NO_CONTENT);
      await settle(fixture);
      await reload({ ...STORED, spokenReplies: false });

      expect(toasts()).toEqual(['common.saved']);
      expect(field<HTMLInputElement>('kc-voice-replies').checked).toBe(false);
    });

    it('goes back and shows the text when the save is refused', async () => {
      await create();

      const input = field<HTMLInputElement>('kc-voice-replies');
      input.checked = false;
      input.dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);
      http.expectOne((request) => request.url === REPLIES_URL && request.method === 'PUT').flush(null, { status: 500, statusText: 'x' });
      await settle(fixture);

      expect(input.checked).toBe(true);
      expect(textOf(field('kc-voice-error'))).toBe('That did not work. Please try again.');
      expect(toasts()).toEqual([]);
    });
  });

  it('says nothing for an error the app handles itself, shows no toast and puts the switch back', async () => {
    TestBed.overrideProvider(KC_ERROR_HANDLED_BY_APP, { useValue: handledByTestApp });
    await create();

    const input = field<HTMLInputElement>('kc-voice-replies');
    input.checked = false;
    input.dispatchEvent(new Event('change', { bubbles: true }));
    await settle(fixture);
    http.expectOne((request) => request.url === REPLIES_URL && request.method === 'PUT').flush(APP_HANDLED_BODY, APP_HANDLED_STATUS);
    await settle(fixture);

    expect(input.checked).toBe(true);
    expect(textOf(field('kc-voice-error'))).toBe('');
    expect(toasts()).toEqual([]);
  });

  describe('the voice', () => {
    it('is saved at once when another one is chosen', async () => {
      await create();

      typeInto(field<HTMLSelectElement>('kc-voice-select'), 'supertonic:F4');
      await settle(fixture);

      const put = savedVoice();
      expect(put.request.body).toEqual({ engine: 'LocalStt', replyVoice: 'supertonic:F4' });
      put.flush(null, NO_CONTENT);
      await settle(fixture);
      await reload({ ...STORED, replyVoice: 'supertonic:F4' });

      expect(field<HTMLSelectElement>('kc-voice-select').value).toBe('supertonic:F4');
    });

    it('goes back without a text when the app handles the error itself', async () => {
      TestBed.overrideProvider(KC_ERROR_HANDLED_BY_APP, { useValue: handledByTestApp });
      await create();

      typeInto(field<HTMLSelectElement>('kc-voice-select'), 'supertonic:M2');
      await settle(fixture);
      savedVoice().flush(APP_HANDLED_BODY, APP_HANDLED_STATUS);
      await settle(fixture);

      expect(field<HTMLSelectElement>('kc-voice-select').value).toBe('supertonic:F1');
      expect(textOf(field('kc-voice-error'))).toBe('');
      expect(toasts()).toEqual([]);
    });

    it('goes back and shows the text when the voice is refused', async () => {
      await create();

      typeInto(field<HTMLSelectElement>('kc-voice-select'), 'supertonic:M2');
      await settle(fixture);
      savedVoice().flush({ errors: { ReplyVoice: ['x'] } }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(field<HTMLSelectElement>('kc-voice-select').value).toBe('supertonic:F1');
      expect(textOf(field('kc-voice-error'))).toBe('TestApp does not accept this voice. Choose it again.');
    });
  });

  describe('the sample', () => {
    it('speaks one fixed sentence in the page language when the voice is ready, also with the switch off', async () => {
      await create({ ...STORED, spokenReplies: false });

      field<HTMLButtonElement>('kc-voice-sample').click();
      await settle(fixture);

      expect(FakeAudioContext.instances).toHaveLength(1);
      const request = http.expectOne(SYNTHESIZE_URL);
      expect(request.request.body).toEqual({ text: 'Hello, this is what the computer voice of TestApp sounds like.', language: 'en' });
      request.flush(new Uint8Array([1, 2, 3, 4]).buffer);
      await settle(fixture);

      expect(field('kc-voice-sample-stop')).not.toBeNull();
      field<HTMLButtonElement>('kc-voice-sample-stop').click();
      await settle(fixture);
      expect(field('kc-voice-sample')).not.toBeNull();
      expect(FakeAudioContext.instances[0].closed).toBe(true);
    });

    it('shows the translated text and no server text when the voice is not installed', async () => {
      await create();

      field<HTMLButtonElement>('kc-voice-sample').click();
      await settle(fixture);
      http.expectOne(SYNTHESIZE_URL).flush(Uint8Array.from([...'{"kind":"VoiceNotInstalled"}'].map((character) => character.charCodeAt(0))).buffer, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(textOf(field('kc-voice-sample-error'))).toBe('The voice is not installed yet. TestApp loads the speech models automatically at the start.');
    });

    it('ends the speech when the card ends', async () => {
      await create();
      field<HTMLButtonElement>('kc-voice-sample').click();
      await settle(fixture);
      http.expectOne(SYNTHESIZE_URL).flush(new Uint8Array([1]).buffer);
      await settle(fixture);

      fixture.destroy();

      expect(FakeAudioContext.instances[0].closed).toBe(true);
    });
  });
  it('card_disables_the_sample_until_the_voice_is_ready_and_shows_not_installed', async () => {
    await create(STORED, { ...READY, ready: false, reason: 'VoiceNotInstalled' });

    expect(field<HTMLButtonElement>('kc-voice-sample').disabled).toBe(true);
    expect(textOf(field('kc-voice-status'))).toBe('The voice is not installed yet. TestApp loads the speech models automatically at the start.');
    field<HTMLButtonElement>('kc-voice-sample').click();
    await settle(fixture);
    http.expectNone(SYNTHESIZE_URL);

    field<HTMLButtonElement>('kc-voice-status-refresh').click();
    await settle(fixture);
    await reload(STORED, READY);

    expect(field<HTMLButtonElement>('kc-voice-sample').disabled).toBe(false);
    expect(textOf(field('kc-voice-status'))).toBe('The voice is ready.');
  });

  it('card_reverts_the_switch_and_shows_the_refusal_key_when_the_save_fails', async () => {
    await create();

    const input = field<HTMLInputElement>('kc-voice-replies');
    input.checked = false;
    input.dispatchEvent(new Event('change', { bubbles: true }));
    await settle(fixture);
    http
      .expectOne((request) => request.url === REPLIES_URL && request.method === 'PUT')
      .flush(null, { status: 413, statusText: 'Payload Too Large' });
    await settle(fixture);

    expect(input.checked).toBe(true);
    expect(textOf(field('kc-voice-error'))).not.toBe('');
    expect(textOf(field('kc-voice-error'))).not.toContain('speech.save-error');
    expect(toasts()).toEqual([]);
  });

  it('card_saves_without_toast_when_the_notifier_has_no_success', async () => {
    const plain = { error: vi.fn<(textKey: string) => void>() };
    await create(STORED, READY, plain);

    const input = field<HTMLInputElement>('kc-voice-replies');
    input.checked = false;
    input.dispatchEvent(new Event('change', { bubbles: true }));
    await settle(fixture);
    http.expectOne((request) => request.url === REPLIES_URL && request.method === 'PUT').flush(null, NO_CONTENT);
    await settle(fixture);
    await reload({ ...STORED, spokenReplies: false });

    expect(field<HTMLInputElement>('kc-voice-replies').checked).toBe(false);
    expect(textOf(field('kc-voice-error'))).toBe('');
    expect(plain.error).not.toHaveBeenCalled();
  });

  it('the_sample_sentence_names_the_app_through_appName', async () => {
    await create();

    field<HTMLButtonElement>('kc-voice-sample').click();
    await settle(fixture);

    const request = http.expectOne(SYNTHESIZE_URL);
    expect(request.request.body).toEqual({ text: 'Hello, this is what the computer voice of TestApp sounds like.', language: 'en' });
    request.flush(null, NO_CONTENT);
    await settle(fixture);
  });

  describe('speech interruption', () => {
    beforeEach(() => globalThis.localStorage.clear());
    afterEach(() => globalThis.localStorage.clear());

    it('has the switch off by default, with the hint about the headset', async () => {
      await create();

      const toggle = field<HTMLInputElement>('kc-voice-barge-in');
      expect(toggle.checked).toBe(false);
      expect(toggle.getAttribute('role')).toBe('switch');
      expect(textOf(field('kc-voice-barge-in-hint'))).toContain('Off by default');
      expect(textOf(field('kc-voice-barge-in-hint'))).toContain('headset');
    });

    it('stores the switch in this browser at once, after asking for the microphone, without a request or a toast', async () => {
      const probe = vi.spyOn(MicrophoneAccessService.prototype, 'probe').mockResolvedValue('ok');
      await create();
      const toggle = field<HTMLInputElement>('kc-voice-barge-in');

      toggle.click();
      await settle(fixture);
      expect(globalThis.localStorage.getItem(BARGE_IN_KEY)).toBe('on');

      toggle.click();
      await settle(fixture);
      expect(globalThis.localStorage.getItem(BARGE_IN_KEY)).toBe('off');
      expect(toasts()).toEqual([]);
      expect(probe).toHaveBeenCalledTimes(1);
      expect(field('kc-voice-barge-in-denied')).toBeNull();
      probe.mockRestore();
    });

    it('keeps the switch off and says why when the microphone is refused', async () => {
      const probe = vi.spyOn(MicrophoneAccessService.prototype, 'probe').mockResolvedValue('denied');
      await create();
      const toggle = field<HTMLInputElement>('kc-voice-barge-in');

      toggle.click();
      await settle(fixture);

      expect(toggle.checked).toBe(false);
      expect(globalThis.localStorage.getItem(BARGE_IN_KEY)).toBe('off');
      expect(textOf(field('kc-voice-barge-in-denied'))).toBe('This needs access to the microphone. Allow the microphone in the browser, then switch it on again.');
      probe.mockRestore();
    });
  });

  describe('news from a linked app', () => {
    it('asks again without replacing the shown state by "Loading"', async () => {
      await create();
      const shown = textOf(field('kc-voice-status'));
      const linked = TestBed.inject(KcLinkedRefreshService);
      linked.register(() => of(null));

      linked.request();
      await settle(fixture);

      expect(textOf(field('kc-voice-status'))).toBe(shown);
      await reload();
    });
  });
});
