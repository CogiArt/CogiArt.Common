// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, input, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SpeechLimits } from '../shared/speech.constants';
import { TestStorageKeys } from '../../testing/speech-storage-keys.testing';
import { AudioInputDevice } from '../shared/audio-input-device.interface';
import { AudioRecording } from '../shared/audio-recording.interface';
import { CaptureStart } from '../shared/capture-start.type';
import { MicrophoneProbe } from '../shared/microphone-probe.type';
import { AudioCaptureService } from '../media/audio-capture.service';
import { AudioPlaybackService } from '../media/audio-playback.service';
import { MicrophoneAccessService } from '../media/microphone-access.service';
import { textOf, typeInto } from '../../testing/dom.testing';
import { CogiArtCommonConfig } from '../../core';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { SpeechMicrophoneTestCardComponent } from './speech-microphone-test-card.component';

const STATUS_URL = '/api/speech/status';
const TRANSCRIBE_URL = '/api/speech/transcribe?language=en';
const USB = 'usb-device-id';
const READY = { engine: 'LocalStt', ready: true, reason: null };

@Component({ selector: 'kc-probe-extras', template: '<span class="probe-extras" [attr.data-topic]="topic()"></span>' })
class ProbeExtrasComponent {
  readonly topic = input<string | null>(null);
  readonly text = input<string | null>(null);
  readonly describedBy = input<string | null>(null);
}

describe('SpeechMicrophoneTestCardComponent', () => {
  let fixture: ComponentFixture<SpeechMicrophoneTestCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let devices: readonly AudioInputDevice[];
  let levelReport: (bars: number) => void;
  const access = {
    isSecureContext: vi.fn<() => boolean>(),
    hasMediaDevices: vi.fn<() => boolean>(),
    listInputs: vi.fn<() => Promise<readonly AudioInputDevice[]>>(),
    probe: vi.fn<(deviceId: string | null) => Promise<MicrophoneProbe>>(),
  };
  const capture = {
    start: vi.fn<(deviceId: string | null, onLevel: (bars: number) => void) => Promise<CaptureStart>>(),
    stop: vi.fn<() => AudioRecording | null>(),
    release: vi.fn<() => void>(),
    muted: signal(false),
  };
  const playback = {
    play: vi.fn<(recording: AudioRecording, onEnded: () => void) => Promise<boolean>>(),
    stop: vi.fn<() => void>(),
    release: vi.fn<() => void>(),
  };

  const create = async (status: object | null = READY, config: Partial<CogiArtCommonConfig> = {}): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SpeechMicrophoneTestCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig(config),
        kcTestTranslation(),
        { provide: MicrophoneAccessService, useValue: access },
        { provide: AudioCaptureService, useValue: capture },
        { provide: AudioPlaybackService, useValue: playback },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SpeechMicrophoneTestCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settleTile();
    if (status !== null) http.expectOne(STATUS_URL).flush(status);
    await settleTile();
  };

  const settleTile = async (): Promise<void> => {
    fixture.detectChanges();
    await new Promise<void>((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();
  };
  const until = (assertion: () => void): Promise<void> =>
    vi.waitFor(() => {
      fixture.detectChanges();
      assertion();
    });
  const el = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const click = async (id: string): Promise<void> => {
    el<HTMLButtonElement>(id).click();
    await settleTile();
  };
  const recordAndStop = async (): Promise<void> => {
    await click('kc-microphone-test-record');
    await click('kc-microphone-test-record');
  };
  const answerTranscription = async (body: object | null, init?: { status: number; statusText: string }): Promise<void> => {
    http.expectOne(TRANSCRIBE_URL).flush(body, init);
    await settleTile();
  };

  beforeEach(() => {
    globalThis.localStorage.clear();
    devices = [
      { deviceId: USB, label: 'USB Microphone' },
      { deviceId: 'built-in', label: 'Built-in' },
    ];
    access.isSecureContext.mockReset().mockReturnValue(true);
    access.hasMediaDevices.mockReset().mockReturnValue(true);
    access.listInputs.mockReset().mockImplementation(async () => devices);
    access.probe.mockReset().mockResolvedValue('ok');
    capture.start.mockReset().mockImplementation(async (_deviceId, onLevel) => {
      levelReport = onLevel;
      return 'started';
    });
    capture.stop.mockReset().mockReturnValue({ samples: new Float32Array(1600).fill(0.1), sampleRate: SpeechLimits.TARGET_SAMPLE_RATE, quiet: false });
    capture.release.mockReset().mockImplementation(() => capture.muted.set(false));
    capture.muted.set(false);
    playback.play.mockReset().mockResolvedValue(true);
    playback.stop.mockReset();
    playback.release.mockReset();
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
    globalThis.localStorage.clear();
  });

  describe('the card', () => {
    it('has the headline, the hint on where the recording goes and the three blocks', async () => {
      await create();

      expect(textOf(host.querySelector('h3#kc-microphone-test-title'))).toBe('Microphone & speech recognition test');
      expect(textOf(el('kc-microphone-test-hint'))).toBe('TestApp does not store the recording. It goes to TestApp and on to your Klacks.Stt, or to the cloud provider when you chose a cloud model.');
      expect(textOf(el('kc-microphone-test-check-title'))).toBe('Check');
      expect(textOf(el('kc-microphone-test-record-title'))).toBe('Recording');
      expect(host.querySelector('section.card .card-body')).not.toBeNull();
      expect(host.querySelector('a')).toBeNull();
    });

    it('shows every command but the check as an icon with a tooltip and an accessible name', async () => {
      await create();

      const names = Array.from(host.querySelectorAll<HTMLButtonElement>('button.icon-command:not(.explain-ask)')).map((button) => [button.id, button.getAttribute('aria-label')]);
      expect(names).toEqual([
        ['kc-microphone-test-refresh', 'Refresh the list of microphones'],
        ['kc-microphone-test-record', 'Record (at most 5 seconds)'],
        ['kc-microphone-test-play', 'Play the recording'],
      ]);
      for (const button of Array.from(host.querySelectorAll<HTMLButtonElement>('button.icon-command:not(.explain-ask)'))) {
        expect(button.getAttribute('title')).toBe(button.getAttribute('aria-label'));
        expect(button.querySelector('fa-icon')).not.toBeNull();
        expect(textOf(button)).toBe('');
      }
    });

    it('adds the explanation extras of the app after the hint with the topic "microphone", and nothing without them', async () => {
      await create();
      expect(host.querySelector('#kc-microphone-test-hint .probe-extras')).toBeNull();
      TestBed.resetTestingModule();

      await create(READY, { explanationExtras: ProbeExtrasComponent });

      expect(host.querySelector('#kc-microphone-test-hint .probe-extras')?.getAttribute('data-topic')).toBe('microphone');
    });

    it('starts the check with a button in words, described by the headline of its block', async () => {
      await create();

      const run = el<HTMLButtonElement>('kc-microphone-test-check-run');
      expect(textOf(run)).toBe('Start');
      expect(run.querySelector('fa-icon')).toBeNull();
      expect(run.getAttribute('aria-describedby')).toBe('kc-microphone-test-check-title');
    });

    it('renders although the browser has no media devices', async () => {
      access.listInputs.mockResolvedValue([]);
      access.hasMediaDevices.mockReturnValue(false);
      await create();

      expect(el('kc-microphone-test-device')).not.toBeNull();
    });
  });

  describe('the microphone picker', () => {
    it('lists the system default first, then the microphones', async () => {
      await create();

      const options = Array.from(el<HTMLSelectElement>('kc-microphone-test-device').options);
      expect(options.map((option) => [option.value, textOf(option)])).toEqual([
        ['', 'System default'],
        [USB, 'USB Microphone'],
        ['built-in', 'Built-in'],
      ]);
      expect(el<HTMLSelectElement>('kc-microphone-test-device').value).toBe('');
      expect(textOf(el('kc-microphone-test-device-hint'))).toBe('');
    });

    it('hints that the names appear after the microphone was allowed, and numbers the nameless ones', async () => {
      devices = [
        { deviceId: 'a', label: '' },
        { deviceId: 'b', label: '' },
      ];
      await create();

      expect(textOf(el('kc-microphone-test-device-hint'))).toBe(
        'The names of the microphones appear after you have allowed the microphone once (run the check or record).',
      );
      expect(Array.from(el<HTMLSelectElement>('kc-microphone-test-device').options).map((option) => textOf(option))).toEqual([
        'System default',
        'Microphone 1',
        'Microphone 2',
      ]);
    });

    it('keeps the choice in the browser and records with it', async () => {
      await create();

      typeInto(el<HTMLSelectElement>('kc-microphone-test-device'), USB);
      await settleTile();

      expect(globalThis.localStorage.getItem(TestStorageKeys.AUDIO_INPUT_DEVICE)).toBe(USB);
      await recordAndStop();
      expect(capture.start.mock.calls[0][0]).toBe(USB);
      await answerTranscription({ text: 'x' });
    });

    it('shows the stored choice when the card opens', async () => {
      globalThis.localStorage.setItem(TestStorageKeys.AUDIO_INPUT_DEVICE, USB);
      await create();

      expect(el<HTMLSelectElement>('kc-microphone-test-device').value).toBe(USB);
    });

    it('shows a chosen microphone that is not connected as such, names it in a hint, and forgets it when the system default is chosen', async () => {
      globalThis.localStorage.setItem(TestStorageKeys.AUDIO_INPUT_DEVICE, USB);
      globalThis.localStorage.setItem(TestStorageKeys.AUDIO_INPUT_LABEL, 'LH-97D LED');
      devices = [{ deviceId: 'built-in', label: 'Built-in' }];
      await create();

      const select = el<HTMLSelectElement>('kc-microphone-test-device');
      expect(select.value).toBe(USB);
      expect(textOf(el('kc-microphone-test-device-missing'))).toBe('LH-97D LED (not connected)');
      expect(textOf(el('kc-microphone-test-device-missing-hint'))).toBe(
        'Your chosen microphone "LH-97D LED" is not connected. Until it is back, TestApp uses the system default.',
      );

      typeInto(select, '');
      await settleTile();

      expect(el('kc-microphone-test-device-missing')).toBeNull();
      expect(el('kc-microphone-test-device-missing-hint')).toBeNull();
      expect(globalThis.localStorage.getItem(TestStorageKeys.AUDIO_INPUT_DEVICE)).toBeNull();
      expect(globalThis.localStorage.getItem(TestStorageKeys.AUDIO_INPUT_LABEL)).toBeNull();
    });

    it('lists the microphones again with the refresh icon', async () => {
      await create();
      devices = [{ deviceId: 'new', label: 'New one' }];

      await click('kc-microphone-test-refresh');

      expect(Array.from(el<HTMLSelectElement>('kc-microphone-test-device').options).map((option) => textOf(option))).toEqual(['System default', 'New one']);
    });

    it('is switched off while a recording runs', async () => {
      await create();

      await click('kc-microphone-test-record');

      expect(el<HTMLSelectElement>('kc-microphone-test-device').disabled).toBe(true);
      await click('kc-microphone-test-record');
      await answerTranscription({ text: 'x' });
      expect(el<HTMLSelectElement>('kc-microphone-test-device').disabled).toBe(false);
    });
  });

  describe('the check', () => {
    it('shows four lines with an icon and a text, none of them checked yet', async () => {
      await create();

      const lines = Array.from(host.querySelectorAll('#kc-microphone-test-checks li'));
      expect(lines.map((line) => textOf(line))).toEqual([
        'Secure connection Not checked yet',
        'Microphone access in the browser Not checked yet',
        'Microphone Not checked yet',
        'Speech recognition Not checked yet',
      ]);
      for (const line of lines) expect(line.querySelector('fa-icon')).not.toBeNull();
      expect(host.querySelector('#kc-microphone-test-checks')?.getAttribute('aria-live')).toBe('polite');
    });

    it('shows ok for every line, each with its own icon and text', async () => {
      await create();

      await click('kc-microphone-test-check-run');
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(textOf(el('kc-microphone-test-check-speech'))).toContain('The speech service answers.'));
      await settleTile();

      expect(Array.from(host.querySelectorAll('#kc-microphone-test-checks li')).map((line) => [line.getAttribute('data-state'), textOf(line)])).toEqual([
        ['ok', 'Secure connection The page runs on https or on localhost.'],
        ['ok', 'Microphone access in the browser The browser offers access to the microphone.'],
        ['ok', 'Microphone The microphone was released.'],
        ['ok', 'Speech recognition The speech service answers.'],
      ]);
      const icons = Array.from(host.querySelectorAll('#kc-microphone-test-checks li fa-icon svg')).map((icon) => icon.getAttribute('data-icon'));
      expect(new Set(icons)).toEqual(new Set(['circle-check']));
    });

    it('names a blocked microphone', async () => {
      access.probe.mockResolvedValue('denied');
      await create();

      await click('kc-microphone-test-check-run');
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(textOf(el('kc-microphone-test-check-microphone'))).toContain('blocked'));

      expect(el('kc-microphone-test-check-microphone').getAttribute('data-state')).toBe('failed');
      expect(textOf(el('kc-microphone-test-check-microphone'))).toBe('Microphone The microphone is blocked for this page.');
      expect(el('kc-microphone-test-check-microphone').querySelector('svg')?.getAttribute('data-icon')).toBe('circle-xmark');
    });

    it('mic_card_shows_the_permission_reset_only_with_the_port_and_reruns_the_check_after_it', async () => {
      access.probe.mockResolvedValue('denied');
      await create();
      await click('kc-microphone-test-check-run');
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(textOf(el('kc-microphone-test-check-microphone'))).toContain('blocked'));
      expect(el('kc-microphone-test-permission-reset')).toBeNull();
      TestBed.resetTestingModule();

      const reset = vi.fn(async () => {
        access.probe.mockResolvedValue('ok');
      });
      await create(READY, { micPermissionReset: reset });
      expect(el('kc-microphone-test-permission-reset')).toBeNull();
      await click('kc-microphone-test-check-run');
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(el('kc-microphone-test-check-speech').getAttribute('data-state')).toBe('ok'));
      expect(el('kc-microphone-test-permission-reset')).not.toBeNull();
      expect(el('kc-microphone-test-permission-reset').getAttribute('aria-label')).toBe('Reset the microphone permission and check again');

      await click('kc-microphone-test-permission-reset');
      await until(() => expect(reset).toHaveBeenCalledTimes(1));
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(el('kc-microphone-test-check-microphone').getAttribute('data-state')).toBe('ok'));

      expect(el('kc-microphone-test-permission-reset')).toBeNull();
    });

    it.each([
      [{ engine: 'None', ready: false, reason: 'NotConfigured' }, 'Speech recognition is switched off (card «Speech recognition»)'],
      [{ engine: 'LocalStt', ready: false, reason: 'Unreachable' }, 'Speech recognition is not running: the speech service of TestApp does not answer. When started from the source code, the start script starts it too, if it is set up on that computer.'],
      [{ engine: 'LocalStt', ready: false, reason: 'Refused' }, 'The speech service refused the request.'],
    ])('names the speech line for the status %j', async (status, text) => {
      await create(READY);

      await click('kc-microphone-test-check-run');
      http.expectOne(STATUS_URL).flush(status);
      await until(() => expect(el('kc-microphone-test-check-speech').getAttribute('data-state')).toBe('failed'));

      expect(textOf(el('kc-microphone-test-check-speech'))).toBe(`Speech recognition ${text}`);
    });

    it('skips the microphone line without a secure context and shows why', async () => {
      access.isSecureContext.mockReturnValue(false);
      access.hasMediaDevices.mockReturnValue(false);
      await create();

      await click('kc-microphone-test-check-run');
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(el('kc-microphone-test-check-speech').getAttribute('data-state')).toBe('ok'));

      expect(el('kc-microphone-test-check-secure-context').getAttribute('data-state')).toBe('failed');
      expect(textOf(el('kc-microphone-test-check-secure-context'))).toContain('neither on https nor on localhost');
      expect(textOf(el('kc-microphone-test-check-microphone'))).toBe('Microphone Not checked (a step before failed)');
      expect(access.probe).not.toHaveBeenCalled();
    });

    it('marks the run command as busy while the check runs, but keeps it focusable', async () => {
      await create();

      await click('kc-microphone-test-check-run');

      const run = el<HTMLButtonElement>('kc-microphone-test-check-run');
      expect(run.getAttribute('aria-disabled')).toBe('true');
      expect(run.disabled).toBe(false);
      http.expectOne(STATUS_URL).flush(READY);
      await until(() => expect(run.getAttribute('aria-disabled')).toBe('false'));
    });
  });

  describe('speech recognition that is not set up', () => {
    it('says where to switch it on, without a link, because the card is in that section itself', async () => {
      await create({ engine: 'None', ready: false, reason: 'NotConfigured' });

      expect(textOf(el('kc-microphone-test-not-configured'))).toBe(
        'Speech recognition is switched off. You can switch it on in the card «Speech recognition» of this section.',
      );
      expect(el('kc-microphone-test-not-configured').querySelector('a')).toBeNull();
      expect(el('kc-microphone-test-not-configured').getAttribute('role')).toBe('status');
    });

    it('says nothing when it is set up, and nothing while the state is not known', async () => {
      await create(READY);
      expect(el('kc-microphone-test-not-configured')).toBeNull();
    });
  });

  describe('the recording', () => {
    it('shows a level meter with a text alternative that follows the level', async () => {
      await create();
      const meter = el('kc-microphone-test-meter');

      expect(meter.getAttribute('role')).toBe('meter');
      expect(meter.getAttribute('aria-label')).toBe('Input level');
      expect(meter.getAttribute('aria-valuemin')).toBe('0');
      expect(meter.getAttribute('aria-valuemax')).toBe('10');
      expect(meter.getAttribute('aria-valuenow')).toBe('0');
      expect(meter.querySelectorAll('.bar').length).toBe(10);
      expect(meter.querySelectorAll('.bar.lit').length).toBe(0);

      await click('kc-microphone-test-record');
      levelReport(4);
      await settleTile();

      expect(meter.getAttribute('aria-valuenow')).toBe('4');
      expect(meter.querySelectorAll('.bar.lit').length).toBe(4);
      await click('kc-microphone-test-record');
      await answerTranscription({ text: 'x' });
      expect(meter.getAttribute('aria-valuenow')).toBe('0');
    });

    it('switches the record command to stop while it records, and says so in words', async () => {
      await create();

      await click('kc-microphone-test-record');

      const record = el<HTMLButtonElement>('kc-microphone-test-record');
      expect(record.getAttribute('aria-label')).toBe('Stop the recording');
      expect(record.classList.contains('tone-active')).toBe(true);
      expect(textOf(el('kc-microphone-test-state'))).toBe('Recording …');
      expect(el('kc-microphone-test-state').getAttribute('role')).toBe('status');
      await click('kc-microphone-test-record');
      await answerTranscription({ text: 'x' });
    });

    it('sends the recording, says "TestApp is recognising the speech …" meanwhile and shows the text in a status box', async () => {
      await create();

      await recordAndStop();

      expect(textOf(el('kc-microphone-test-state'))).toBe('TestApp is recognising the speech …');
      expect(el<HTMLButtonElement>('kc-microphone-test-record').getAttribute('aria-disabled')).toBe('true');
      await answerTranscription({ text: 'Guten Morgen' });

      expect(textOf(el('kc-microphone-test-state'))).toBe('');
      expect(textOf(el('kc-microphone-test-result'))).toBe('Guten Morgen');
      expect(el('kc-microphone-test-result').getAttribute('role')).toBe('status');
      expect(textOf(el('kc-microphone-test-error'))).toBe('');
      expect(el<HTMLButtonElement>('kc-microphone-test-record').getAttribute('aria-disabled')).toBe('false');
    });

    it('shows a recognised text as text, never as markup', async () => {
      await create();

      await recordAndStop();
      await answerTranscription({ text: '<img src=x onerror=alert(1)>' });

      expect(textOf(el('kc-microphone-test-result'))).toBe('<img src=x onerror=alert(1)>');
      expect(el('kc-microphone-test-result').querySelector('img')).toBeNull();
    });

    it('says "Nothing was recognised." for an empty text', async () => {
      await create();

      await recordAndStop();
      await answerTranscription({ text: '' });

      expect(textOf(el('kc-microphone-test-result'))).toBe('Nothing was recognised.');
    });

    it.each([
      [409, { kind: 'NotConfigured' }, 'Speech recognition is switched off. Switch it on in the settings, section «Speech».'],
      [429, { kind: 'Busy' }, 'Speech recognition is busy right now. Try again in a moment.'],
      [502, { kind: 'Unreachable' }, 'Speech recognition is not running right now.'],
      [502, { kind: 'Refused' }, 'The speech service refused or did not carry out the request (for example a model that is not installed).'],
      [502, { kind: 'BadAnswer' }, 'The speech service gave an unreadable answer.'],
      [413, null, 'The recording is too large.'],
      [415, null, 'The recording was not accepted.'],
      [400, null, 'The recording was not accepted.'],
      [500, null, 'That did not work. Please try again.'],
    ])('shows in words what a %i answer %j means, in an alert', async (status, body, text) => {
      await create();

      await recordAndStop();
      await answerTranscription(body, { status, statusText: 'x' });

      expect(textOf(el('kc-microphone-test-error'))).toBe(text);
      expect(el('kc-microphone-test-error').getAttribute('role')).toBe('alert');
      expect(textOf(el('kc-microphone-test-result'))).toBe('');
    });

    it('says "TestApp does not answer" when the API is not reachable', async () => {
      await create();

      await recordAndStop();
      http.expectOne(TRANSCRIBE_URL).error(new ProgressEvent('error'));
      await settleTile();

      expect(textOf(el('kc-microphone-test-error'))).toContain('TestApp does not answer');
    });

    it('says nothing for a 401: the sign-in page takes over', async () => {
      await create();

      await recordAndStop();
      await answerTranscription(null, { status: 401, statusText: 'Unauthorized' });

      expect(textOf(el('kc-microphone-test-error'))).toBe('');
    });

    it('says that a muted microphone delivers no sound, never the quiet hint, and sends nothing', async () => {
      capture.start.mockImplementation(async () => {
        capture.muted.set(true);
        return 'started';
      });
      await create();

      await click('kc-microphone-test-record');

      expect(textOf(el('kc-microphone-test-quiet'))).toBe(
        'The microphone delivers no sound. It is probably muted: on the microphone itself, with a key on the keyboard or the headset, or in the sound settings of the computer.',
      );
      expect(textOf(el('kc-microphone-test-error'))).toBe('');
      http.expectNone(TRANSCRIBE_URL);
    });

    it('does not send a recording that is over the size limit of the API, and says so', async () => {
      capture.stop.mockReturnValue({ samples: new Float32Array(SpeechLimits.MAX_AUDIO_BYTES / 2), sampleRate: SpeechLimits.TARGET_SAMPLE_RATE, quiet: false });
      await create();

      await recordAndStop();

      http.expectNone(TRANSCRIBE_URL);
      expect(textOf(el('kc-microphone-test-error'))).toBe('The recording is too large.');
    });

    it.each([
      ['denied', 'The microphone is blocked for this page. Allow it in the browser settings for this page.'],
      ['no-device', 'No microphone was found. Connect one and refresh the list.'],
      ['failed', 'The recording could not be started. Perhaps another program is using the microphone.'],
    ] as const)('shows its own text for a microphone that is %s', async (failure, text) => {
      capture.start.mockResolvedValue(failure);
      await create();

      await click('kc-microphone-test-record');

      expect(textOf(el('kc-microphone-test-error'))).toBe(text);
      expect(el('kc-microphone-test-record').getAttribute('aria-label')).toBe('Record (at most 5 seconds)');
    });

    it('says nothing was recorded when the stop command comes before any sound', async () => {
      capture.stop.mockReturnValue(null);
      await create();

      await recordAndStop();

      expect(textOf(el('kc-microphone-test-error'))).toBe('Nothing was recorded.');
      http.expectNone(TRANSCRIBE_URL);
    });
  });

  describe('the playback', () => {
    it('cannot be started without a recording, and then plays the recording and stops it again', async () => {
      await create();
      expect(el<HTMLButtonElement>('kc-microphone-test-play').getAttribute('aria-disabled')).toBe('true');
      await click('kc-microphone-test-play');
      expect(playback.play).not.toHaveBeenCalled();

      await recordAndStop();
      await answerTranscription({ text: 'x' });
      expect(el<HTMLButtonElement>('kc-microphone-test-play').getAttribute('aria-disabled')).toBe('false');
      await click('kc-microphone-test-play');

      expect(playback.play).toHaveBeenCalledTimes(1);
      expect(el('kc-microphone-test-play').getAttribute('aria-label')).toBe('Stop playback');
      await click('kc-microphone-test-play');
      expect(playback.stop).toHaveBeenCalled();
      expect(el('kc-microphone-test-play').getAttribute('aria-label')).toBe('Play the recording');
    });

    it('goes back to "Play the recording" when the playback ends by itself', async () => {
      await create();
      await recordAndStop();
      await answerTranscription({ text: 'x' });
      await click('kc-microphone-test-play');

      playback.play.mock.calls[0][1]();
      await settleTile();

      expect(el('kc-microphone-test-play').getAttribute('aria-label')).toBe('Play the recording');
    });

    it('says so when the playback is not possible', async () => {
      playback.play.mockResolvedValue(false);
      await create();
      await recordAndStop();
      await answerTranscription({ text: 'x' });

      await click('kc-microphone-test-play');

      expect(textOf(el('kc-microphone-test-error'))).toBe('The playback is not possible.');
    });
  });

  describe('when the card ends', () => {
    it('releases the microphone and the playback, and does not touch the page afterwards', async () => {
      await create();
      await click('kc-microphone-test-record');

      fixture.destroy();

      expect(capture.release).toHaveBeenCalled();
      expect(playback.release).toHaveBeenCalled();
    });

    it('cancels a request that is still open', async () => {
      await create();
      await recordAndStop();
      const request = http.expectOne(TRANSCRIBE_URL);

      fixture.destroy();

      expect(request.cancelled).toBe(true);
    });
  });
});
