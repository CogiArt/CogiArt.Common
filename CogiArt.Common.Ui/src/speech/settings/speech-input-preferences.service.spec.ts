// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { MicrophoneAccessService } from '../media/microphone-access.service';
import { MicrophoneProbe } from '../shared/microphone-probe.type';
import { SpeechInputPreferencesService } from './speech-input-preferences.service';

const PAUSE_KEY = 'test.speech-pause-ms';
const TALK_MODE_KEY = 'test.talk-mode';
const BARGE_IN_KEY = 'test.barge-in';

describe('SpeechInputPreferencesService', () => {
  let probe: ReturnType<typeof vi.fn<(deviceId: string | null) => Promise<MicrophoneProbe>>>;

  const configure = (storagePrefix?: string): void => {
    TestBed.configureTestingModule({
      providers: [kcTestConfig(storagePrefix ? { storagePrefix } : {}), { provide: MicrophoneAccessService, useValue: { probe } }],
    });
  };

  beforeEach(() => {
    globalThis.localStorage.clear();
    probe = vi.fn<(deviceId: string | null) => Promise<MicrophoneProbe>>(async () => 'ok');
  });

  afterEach(() => {
    globalThis.localStorage.clear();
    TestBed.resetTestingModule();
  });

  it('starts with a pause of 1000 ms, the talk mode and speech interruption off when nothing is stored', () => {
    configure();
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    expect(preferences.pauseMs()).toBe(1000);
    expect(preferences.talkMode()).toBe(false);
    expect(preferences.bargeIn()).toBe(false);
  });

  it('reads what this browser stored', () => {
    globalThis.localStorage.setItem(PAUSE_KEY, '2200');
    globalThis.localStorage.setItem(TALK_MODE_KEY, 'on');
    globalThis.localStorage.setItem(BARGE_IN_KEY, 'on');
    configure();

    const preferences = TestBed.inject(SpeechInputPreferencesService);

    expect(preferences.pauseMs()).toBe(2200);
    expect(preferences.talkMode()).toBe(true);
    expect(preferences.bargeIn()).toBe(true);
  });

  it('stores speech interruption at once and asks for the microphone once before switching it on', async () => {
    configure();
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    expect(await preferences.switchBargeIn(true)).toBe(true);

    expect(probe).toHaveBeenCalledTimes(1);
    expect(globalThis.localStorage.getItem(BARGE_IN_KEY)).toBe('on');

    expect(await preferences.switchBargeIn(false)).toBe(false);
    expect(probe).toHaveBeenCalledTimes(1);
    expect(globalThis.localStorage.getItem(BARGE_IN_KEY)).toBe('off');
  });

  it('keeps speech interruption off when the switch goes off while the microphone question is still open', async () => {
    let answer: (probe: MicrophoneProbe) => void = () => undefined;
    probe.mockReturnValue(new Promise<MicrophoneProbe>((resolve) => (answer = resolve)));
    configure();
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    const switchingOn = preferences.switchBargeIn(true);
    expect(await preferences.switchBargeIn(false)).toBe(false);
    answer('ok');

    expect(await switchingOn).toBe(false);
    expect(preferences.bargeIn()).toBe(false);
    expect(globalThis.localStorage.getItem(BARGE_IN_KEY)).toBe('off');
  });

  it('keeps speech interruption off when the microphone is refused', async () => {
    probe.mockResolvedValue('denied');
    configure();
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    expect(await preferences.switchBargeIn(true)).toBe(false);

    expect(preferences.bargeIn()).toBe(false);
    expect(globalThis.localStorage.getItem(BARGE_IN_KEY)).toBe('off');
  });

  it('storage_key_with_prefix_auditus_dot_is_auditus_barge_in', async () => {
    globalThis.localStorage.setItem('auditus.barge-in', 'on');
    configure('auditus.');
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    expect(preferences.bargeIn()).toBe(true);
    await preferences.switchBargeIn(false);

    expect(globalThis.localStorage.getItem('auditus.barge-in')).toBe('off');
  });

  it('stores the pause at once, clamped', () => {
    configure();
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    preferences.setPauseMs(4000);

    expect(preferences.pauseMs()).toBe(3000);
    expect(globalThis.localStorage.getItem(PAUSE_KEY)).toBe('3000');
  });

  it('keeps the talk mode in this browser, off by default, and asks for the microphone before switching it on', async () => {
    configure();
    const preferences = TestBed.inject(SpeechInputPreferencesService);
    expect(preferences.talkMode()).toBe(false);

    expect(await preferences.switchTalkMode(true)).toBe('ok');
    expect(preferences.talkMode()).toBe(true);
    expect(globalThis.localStorage.getItem(TALK_MODE_KEY)).toBe('on');

    expect(await preferences.switchTalkMode(false)).toBe('ok');
    expect(probe).toHaveBeenCalledTimes(1);
    expect(globalThis.localStorage.getItem(TALK_MODE_KEY)).toBe('off');
  });

  it('keeps the last click when the switch goes off while the microphone question is still open', async () => {
    let answer: (probe: MicrophoneProbe) => void = () => undefined;
    probe.mockReturnValue(new Promise<MicrophoneProbe>((resolve) => (answer = resolve)));
    configure();
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    const switchingOn = preferences.switchTalkMode(true);
    expect(await preferences.switchTalkMode(false)).toBe('ok');
    answer('ok');

    expect(await switchingOn).toBe('ok');
    expect(preferences.talkMode()).toBe(false);
    expect(globalThis.localStorage.getItem(TALK_MODE_KEY)).toBe('off');
  });

  it('keeps the talk mode off and says why when the microphone is refused', async () => {
    probe.mockResolvedValue('denied');
    configure();
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    expect(await preferences.switchTalkMode(true)).toBe('denied');

    expect(preferences.talkMode()).toBe(false);
    expect(globalThis.localStorage.getItem(TALK_MODE_KEY)).toBe('off');
  });

  it('reads and writes the keys an app with the prefix "auditus." already has', async () => {
    globalThis.localStorage.setItem('auditus.speech-pause-ms', '1800');
    configure('auditus.');
    const preferences = TestBed.inject(SpeechInputPreferencesService);

    expect(preferences.pauseMs()).toBe(1800);
    await preferences.switchTalkMode(true);

    expect(globalThis.localStorage.getItem('auditus.talk-mode')).toBe('on');
  });
});
