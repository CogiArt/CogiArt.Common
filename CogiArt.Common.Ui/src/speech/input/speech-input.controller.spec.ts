// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Observable, Subject } from 'rxjs';
import { Conversation } from '../conversation/conversation.constants';
import { SpeechUseService } from '../shared/speech-use.service';
import { SpeechStorageKeys } from '../shared/speech-storage-keys.constants';
import { TalkKey } from '../shared/speech-input.constants';
import { KC_ERROR_HANDLED_BY_APP, KC_SPEECH_INPUT_HOOKS, KcShellBridgeService, PreferenceStorageService, UiLanguage } from '../../core';
import { AudioRecording } from '../shared/audio-recording.interface';
import { CaptureStart } from '../shared/capture-start.type';
import { SpeechStatus } from '../shared/speech-status.interface';
import { TranscriptionResult } from '../shared/transcription-result.interface';
import { DataSpeechService } from '../shared/data-speech.service';
import { AudioCaptureService } from '../media/audio-capture.service';
import { MicrophoneAccessService } from '../media/microphone-access.service';
import { LanguageService } from '../../language';
import { SpeechInputPreferencesService } from '../settings/speech-input-preferences.service';
import { SpeechOutputController } from '../output/speech-output.controller';
import { SpeechInputController } from './speech-input.controller';
import { SpeechConversationFlagService } from '../conversation/speech-conversation-flag.service';
import { KcFrontService } from '../../frame/outside/kc-front.service';
import { APP_HANDLED_BODY, APP_HANDLED_STATUS, handledByTestApp } from '../../testing/handled-by-app.testing';

const RECORDING: AudioRecording = { samples: new Float32Array(1600).fill(0.1), sampleRate: 16000, quiet: false };
const READY: SpeechStatus = { engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready' };
const BLOCK_MS = 128;
const LOUD = 0.05;
const ECHO = 0.02;
const QUIET = 0.001;

describe('SpeechInputController', () => {
  let microphone: SpeechInputController;
  let language: WritableSignal<UiLanguage>;
  let capture: {
    start: ReturnType<typeof vi.fn>;
    stop: ReturnType<typeof vi.fn>;
    release: ReturnType<typeof vi.fn>;
    keepAll: ReturnType<typeof vi.fn>;
    session: WritableSignal<number | null>;
    muted: WritableSignal<boolean>;
    busy: ReturnType<typeof vi.fn>;
  };
  let access: { microphoneGranted: ReturnType<typeof vi.fn> };
  let starting: boolean;
  let api: { status: ReturnType<typeof vi.fn>; transcribe: ReturnType<typeof vi.fn> };
  let hooks: { beforeRecording: ReturnType<typeof vi.fn> };
  let output: { stop: ReturnType<typeof vi.fn>; answering: WritableSignal<boolean> };
  let order: string[];
  let corrections: string[];
  let preferences: {
    pauseMs: WritableSignal<number>;
    bargeIn: WritableSignal<boolean>;
    talkMode: WritableSignal<boolean>;
    switchTalkMode: ReturnType<typeof vi.fn>;
    adopt: ReturnType<typeof vi.fn>;
  };
  let onBlock: (rms: number, blockMs: number) => void;
  let storage: { read: ReturnType<typeof vi.fn> };
  let folded: ((message: { type: string }) => void)[];
  let statusAnswer: Subject<SpeechStatus>;
  let transcription: Subject<TranscriptionResult>;
  let onLost: () => void;
  let heard: string[];
  let originals: (string | null)[];

  const record = async (): Promise<void> => {
    microphone.toggle();
    await vi.advanceTimersByTimeAsync(0);
  };
  const blocks = (rms: number, count: number): void => {
    for (let index = 0; index < count; index++) onBlock(rms, BLOCK_MS);
  };
  const ready = (): void => {
    microphone.refresh();
    statusAnswer.next(READY);
  };
  const startReply = async (): Promise<void> => {
    output.answering.set(true);
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(0);
  };

  beforeEach(() => {
    vi.useFakeTimers();
    language = signal<UiLanguage>('de');
    folded = [];
    statusAnswer = new Subject<SpeechStatus>();
    transcription = new Subject<TranscriptionResult>();
    capture = {
      start: vi.fn(
        async (
          _device: string | null,
          _onLevel: (bars: number) => void,
          lost: () => void,
          _seconds: number,
          block: (rms: number, blockMs: number) => void,
        ): Promise<CaptureStart> => {
          onLost = lost;
          onBlock = block;
          capture.session.set((capture.session() ?? 0) + 1);
          return 'started';
        },
      ),
      stop: vi.fn(() => {
        capture.session.set(null);
        capture.muted.set(false);
        return RECORDING;
      }),
      release: vi.fn(() => {
        capture.session.set(null);
        capture.muted.set(false);
      }),
      keepAll: vi.fn(),
      session: signal<number | null>(null),
      muted: signal(false),
      busy: vi.fn(() => starting || capture.session() !== null),
    };
    starting = false;
    access = { microphoneGranted: vi.fn(async () => true) };
    api = { status: vi.fn(() => statusAnswer.asObservable()), transcribe: vi.fn(() => transcription.asObservable()) };
    order = [];
    hooks = { beforeRecording: vi.fn(() => order.push('hook')) };
    output = {
      stop: vi.fn(() => {
        order.push('stop voice');
        output.answering.set(false);
      }),
      answering: signal(false),
    };
    preferences = {
      pauseMs: signal(1000),
      bargeIn: signal(false),
      talkMode: signal(false),
      adopt: vi.fn(),
      switchTalkMode: vi.fn(async (on: boolean) => {
        preferences.talkMode.set(on);
        return 'ok';
      }),
    };
    storage = { read: vi.fn(() => null) };
    TestBed.configureTestingModule({
      providers: [
        { provide: AudioCaptureService, useValue: capture },
        { provide: DataSpeechService, useValue: api },
        { provide: PreferenceStorageService, useValue: storage },
        { provide: LanguageService, useValue: { language } },
        { provide: KC_SPEECH_INPUT_HOOKS, useValue: hooks },
        { provide: SpeechOutputController, useValue: output },
        {
          provide: KcShellBridgeService,
          useValue: {
            onMessage: (listener: (message: { type: string }) => void) => {
              folded.push(listener);
              return () => undefined;
            },
          },
        },
        SpeechInputController,
        { provide: SpeechInputPreferencesService, useValue: preferences },
        { provide: MicrophoneAccessService, useValue: access },
        { provide: KC_ERROR_HANDLED_BY_APP, useValue: handledByTestApp },
      ],
    });
    microphone = TestBed.inject(SpeechInputController);
    heard = [];
    originals = [];
    corrections = [];
    microphone.transcripts.subscribe((spoken) => {
      heard.push(spoken.text);
      originals.push(spoken.beforeCleanup);
      corrections.push(spoken.correction);
    });
  });

  afterEach(() => {
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('says that consent is what speech input waits for, only while it is off', () => {
    microphone.refresh();
    statusAnswer.next({ ...READY, ready: false, cloudConsentNeeded: true });
    expect(microphone.consentNeeded()).toBe(true);

    ready();
    expect(microphone.consentNeeded()).toBe(false);
  });

  it('says that a service has to be chosen when there is no local one and nothing else is in the way', () => {
    microphone.refresh();
    statusAnswer.next({ ...READY, ready: false, reason: 'NoLocalService' });
    expect(microphone.choiceNeeded()).toBe(true);

    microphone.refresh();
    statusAnswer.next({ ...READY, ready: false, reason: 'NotConfigured' });
    expect(microphone.choiceNeeded()).toBe(false);
  });

  describe('when the shell folds the bar', () => {
    const fold = (): void => folded.forEach((listener) => listener({ type: 'folded' }));

    it('ends a running recording and sends it, and stops the voice', async () => {
      ready();
      await record();
      output.stop.mockClear();

      fold();

      expect(microphone.phase()).toBe('sending');
      expect(output.stop).toHaveBeenCalled();
    });

    it('drops a recording that is still starting', () => {
      ready();
      microphone.toggle();

      fold();

      expect(microphone.phase()).toBe('idle');
    });

    it('keeps a recording that is already being recognised', async () => {
      ready();
      await record();
      microphone.toggle();

      fold();
      transcription.next({ text: 'kept', correction: 'Skipped' } as unknown as TranscriptionResult);

      expect(heard).toEqual(['kept']);
    });
  });

  describe('when a frame hides the app', () => {
    const hide = (): void => {
      TestBed.inject(KcFrontService).set(false);
      TestBed.tick();
    };

    it('ends the recording, so the recognised text still reaches the field', async () => {
      await record();

      hide();

      expect(microphone.phase()).toBe('sending');
      expect(capture.stop).toHaveBeenCalledTimes(1);
      transcription.next({ text: 'Guten Tag', correction: 'skipped' });
      expect(heard).toEqual(['Guten Tag']);
    });

    it('starts no recording while it is hidden', async () => {
      hide();

      await record();

      expect(capture.start).not.toHaveBeenCalled();
    });
  });

  describe('when the window of the bar is hidden', () => {
    let visibility: DocumentVisibilityState;
    const changeVisibility = (state: DocumentVisibilityState): void => {
      visibility = state;
      document.dispatchEvent(new Event('visibilitychange'));
    };

    beforeEach(() => {
      visibility = 'visible';
      Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => visibility });
    });

    afterEach(() => {
      delete (document as unknown as Record<string, unknown>)['visibilityState'];
    });

    it('ends a running recording and sends it, so the recognised text still reaches the field', async () => {
      await record();

      changeVisibility('hidden');

      expect(microphone.phase()).toBe('sending');
      expect(capture.stop).toHaveBeenCalledTimes(1);
      transcription.next({ text: 'Guten Tag', correction: 'skipped' });
      expect(heard).toEqual(['Guten Tag']);
    });

    it('leaves the choice of the model to the settings: a dictation is never sent as local only', async () => {
      await record();
      microphone.toggle();

      expect(api.transcribe.mock.calls[0].slice(2)).toEqual([true]);
    });

    it('ends a recording of the held talk key too, and letting the key go later changes nothing', async () => {
      preferences.talkMode.set(true);
      microphone.talk();
      await vi.advanceTimersByTimeAsync(0);

      changeVisibility('hidden');
      microphone.endTalk();

      expect(microphone.phase()).toBe('sending');
      expect(api.transcribe).toHaveBeenCalledTimes(1);
    });

    it('drops a recording that is still starting and sends nothing', async () => {
      microphone.toggle();
      expect(microphone.phase()).toBe('starting');

      changeVisibility('hidden');
      await vi.advanceTimersByTimeAsync(0);

      expect(microphone.phase()).toBe('idle');
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('lets a text that is already being sent arrive', async () => {
      await record();
      microphone.toggle();

      changeVisibility('hidden');
      transcription.next({ text: 'Guten Tag', correction: 'skipped' });

      expect(heard).toEqual(['Guten Tag']);
    });

    it('keeps recording when the document only reports that it is visible', async () => {
      await record();

      changeVisibility('visible');

      expect(microphone.phase()).toBe('recording');
      expect(capture.stop).not.toHaveBeenCalled();
    });

    it('does nothing for a window that was hidden before the controller saw any change', async () => {
      visibility = 'hidden';

      await record();

      expect(microphone.phase()).toBe('recording');
      expect(capture.stop).not.toHaveBeenCalled();
    });

    it('stops reacting once the controller is destroyed', async () => {
      await record();
      TestBed.resetTestingModule();
      const releases = capture.release.mock.calls.length;

      changeVisibility('hidden');

      expect(capture.stop).not.toHaveBeenCalled();
      expect(capture.release).toHaveBeenCalledTimes(releases);
    });
  });

  it('counts a recording given up as lost, and cancelling while idle as nothing', async () => {
    microphone.cancel();
    const idle = microphone.failures();
    await record();
    microphone.cancel();

    expect([idle, microphone.failures()]).toEqual([0, 1]);
  });

  it('is available only while the recognition is ready', () => {
    expect(microphone.available()).toBe(false);

    microphone.refresh();
    statusAnswer.next({ engine: 'LocalStt', ready: false, reason: 'Unreachable', chosenModel: 'Ready' });
    expect(microphone.available()).toBe(false);

    microphone.refresh();
    statusAnswer.next(READY);
    expect(microphone.available()).toBe(true);
  });

  describe('a status that fails while a conversation runs', () => {
    const failing = (times: number): { asked: () => number } => {
      let asked = 0;
      api.status.mockReturnValue(
        new Observable<SpeechStatus>((subscriber) => {
          if (++asked <= times) subscriber.error(new HttpErrorResponse({ status: 500 }));
          else subscriber.next({ engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready', localRecognition: true });
        }),
      );
      return { asked: () => asked };
    };
    const askInConversation = async (times: number): Promise<number> => {
      ready();
      TestBed.inject(SpeechConversationFlagService).begin(() => undefined);
      const status = failing(times);
      microphone.refresh();
      await vi.advanceTimersByTimeAsync(Conversation.STATUS_RETRIES * Conversation.STATUS_RETRY_DELAY_MS);
      return status.asked();
    };

    it('is asked twice more and keeps the status when one of them answers', async () => {
      expect(await askInConversation(Conversation.STATUS_RETRIES)).toBe(Conversation.STATUS_RETRIES + 1);
      expect(microphone.status()).not.toBeNull();
    });

    it('is given up after the second further try', async () => {
      expect(await askInConversation(Number.MAX_SAFE_INTEGER)).toBe(Conversation.STATUS_RETRIES + 1);
      expect(microphone.status()).toBeNull();
    });
  });

  it('is not available when the status cannot be read', () => {
    microphone.refresh();
    statusAnswer.error(new Error('no answer'));

    expect(microphone.available()).toBe(false);
  });

  it('tells the app before it starts the system default microphone with the 30 second cap, and records', async () => {
    await record();

    expect(hooks.beforeRecording).toHaveBeenCalledTimes(1);
    expect(capture.start).toHaveBeenCalledWith(null, expect.any(Function), expect.any(Function), 30, expect.any(Function), false);
    expect(microphone.phase()).toBe('recording');
  });

  it('uses the microphone chosen in the profile test, and falls back to the default when it is gone', async () => {
    storage.read.mockImplementation((key: string) => (key === SpeechStorageKeys.AUDIO_INPUT_DEVICE ? 'usb-1' : null));
    capture.start.mockResolvedValueOnce('no-device').mockResolvedValueOnce('started');

    await record();

    expect(capture.start.mock.calls.map((call) => call[0])).toEqual(['usb-1', null]);
    expect(microphone.phase()).toBe('recording');
  });

  describe('a missing or muted microphone', () => {
    const storeChoice = (label: string | null): void => {
      storage.read.mockImplementation((key: string) => {
        if (key === SpeechStorageKeys.AUDIO_INPUT_DEVICE) return 'usb-1';
        return key === SpeechStorageKeys.AUDIO_INPUT_LABEL ? label : null;
      });
    };
    const unplugged = (): void => {
      capture.start.mockImplementation(
        async (device: string | null, _onLevel: (bars: number) => void, lost: () => void, _seconds: number, block: (rms: number, blockMs: number) => void): Promise<CaptureStart> => {
          if (device !== null) return 'no-device';
          onLost = lost;
          onBlock = block;
          capture.session.set((capture.session() ?? 0) + 1);
          return 'started';
        },
      );
    };
    const mutedAtStart = (): void => {
      const open = capture.start.getMockImplementation();
      capture.start.mockImplementation(async (...args: unknown[]) => {
        const started = await (open as (...values: unknown[]) => Promise<CaptureStart>)(...args);
        if (started === 'started') capture.muted.set(true);
        return started;
      });
    };

    it('a_missing_chosen_microphone_falls_back_to_the_default_and_names_it', async () => {
      storeChoice('LH-97D LED');
      unplugged();

      await record();

      expect(microphone.phase()).toBe('recording');
      expect(microphone.messageKey()).toBe('settings.speech.microphone.device.missing');
      expect(microphone.messageParams()).toEqual({ name: 'LH-97D LED' });

      microphone.toggle();
      expect(api.transcribe).toHaveBeenCalledTimes(1);
    });

    it('speaks of the chosen microphone in general words when no name was kept', async () => {
      storeChoice(null);
      unplugged();

      await record();

      expect(microphone.messageKey()).toBe('settings.speech.microphone.device.missing-unnamed');
      expect(microphone.messageParams()).toEqual({});
    });

    it('says nothing about a missing microphone when the chosen one opens', async () => {
      storeChoice('LH-97D LED');

      await record();

      expect(microphone.messageKey()).toBeNull();
    });

    it('a_muted_microphone_sends_nothing', async () => {
      mutedAtStart();

      await record();
      TestBed.tick();

      expect(microphone.phase()).toBe('idle');
      expect(capture.release).toHaveBeenCalled();
      expect(microphone.messageKey()).toBe('settings.speech.microphone.record.muted');
      microphone.toggle();
      await vi.advanceTimersByTimeAsync(0);
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('says both facts in one text when the chosen microphone is missing and the system default is muted', async () => {
      storeChoice('LH-97D LED');
      unplugged();
      mutedAtStart();

      await record();

      expect(microphone.phase()).toBe('idle');
      expect(microphone.messageKey()).toBe('settings.speech.microphone.device.missing-muted');
      expect(microphone.messageParams()).toEqual({ name: 'LH-97D LED' });
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('ends the recording at once when the microphone is muted while recording, and sends nothing', async () => {
      await record();
      expect(microphone.phase()).toBe('recording');

      capture.muted.set(true);
      TestBed.tick();

      expect(microphone.phase()).toBe('idle');
      expect(capture.release).toHaveBeenCalled();
      expect(capture.stop).not.toHaveBeenCalled();
      expect(microphone.messageKey()).toBe('settings.speech.microphone.record.muted');
      await vi.advanceTimersByTimeAsync(30_000);
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('names both facts when the system default that stood in is muted later', async () => {
      storeChoice(null);
      unplugged();
      await record();

      capture.muted.set(true);
      TestBed.tick();

      expect(microphone.messageKey()).toBe('settings.speech.microphone.device.missing-muted-unnamed');
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('stops listening when its bar is gone, lets the reply be read and does not open again until the bar is shown', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();
      expect(microphone.listening()).toBe(true);
      output.stop.mockClear();
      capture.start.mockClear();

      microphone.endForHiddenBar();
      TestBed.tick();

      expect(microphone.listening()).toBe(false);
      expect(microphone.barUnseen()).toBe(true);
      expect(output.stop).not.toHaveBeenCalled();

      output.answering.set(false);
      TestBed.tick();
      await startReply();
      expect(capture.start).not.toHaveBeenCalled();

      microphone.barShown();
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(0);
      expect(microphone.listening()).toBe(true);
    });

    it('never shows anything for a missing or muted microphone while it only listens over a reply', async () => {
      storeChoice('LH-97D LED');
      unplugged();
      preferences.bargeIn.set(true);
      ready();
      await startReply();
      expect(microphone.listening()).toBe(true);

      capture.muted.set(true);
      TestBed.tick();

      expect(microphone.messageKey()).toBeNull();
      expect(microphone.phase()).toBe('idle');
      expect(output.stop).not.toHaveBeenCalled();
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('names the missing microphone when the listening turns into a recording', async () => {
      storeChoice('LH-97D LED');
      unplugged();
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      blocks(LOUD, 4);

      expect(microphone.phase()).toBe('recording');
      expect(microphone.messageKey()).toBe('settings.speech.microphone.device.missing');
    });

    it('ends a recording that began by interrupting a reply when the microphone is muted, sends nothing and says both facts', async () => {
      storeChoice('LH-97D LED');
      unplugged();
      preferences.bargeIn.set(true);
      ready();
      await startReply();
      blocks(LOUD, 4);
      expect(microphone.phase()).toBe('recording');

      capture.muted.set(true);
      TestBed.tick();

      expect(microphone.phase()).toBe('idle');
      expect(microphone.messageKey()).toBe('settings.speech.microphone.device.missing-muted');
      expect(microphone.messageParams()).toEqual({ name: 'LH-97D LED' });
      await vi.advanceTimersByTimeAsync(30_000);
      expect(capture.stop).not.toHaveBeenCalled();
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('ends a recording that began by interrupting a reply with the muted text when the chosen microphone opened', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();
      blocks(LOUD, 4);

      capture.muted.set(true);
      TestBed.tick();

      expect(microphone.phase()).toBe('idle');
      expect(microphone.messageKey()).toBe('settings.speech.microphone.record.muted');
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    describe('in the talk mode', () => {
      const holdKey = async (): Promise<void> => {
        preferences.talkMode.set(true);
        microphone.talk();
        await vi.advanceTimersByTimeAsync(0);
        TestBed.tick();
      };
      const phone = (): SpeechInputController => {
        vi.spyOn(globalThis.navigator, 'userAgent', 'get').mockReturnValue('Mozilla/5.0 (Linux; Android 15) Mobile');
        return TestBed.runInInjectionContext(() => new SpeechInputController());
      };

      afterEach(() => vi.restoreAllMocks());

      it('ends a recording of the held key whose microphone is muted at the start, and letting the key go keeps the text and sends nothing', async () => {
        mutedAtStart();

        await holdKey();
        expect(microphone.phase()).toBe('idle');
        expect(microphone.messageKey()).toBe('settings.speech.microphone.record.muted');

        microphone.endTalk();
        await vi.advanceTimersByTimeAsync(30_000);

        expect(microphone.messageKey()).toBe('settings.speech.microphone.record.muted');
        expect(capture.stop).not.toHaveBeenCalled();
        expect(api.transcribe).not.toHaveBeenCalled();
      });

      it('ends a recording of the held key at once when the microphone is muted while the key is held, and sends nothing when it is let go', async () => {
        await holdKey();
        await vi.advanceTimersByTimeAsync(TalkKey.MIN_RECORDING_MS);
        expect(microphone.phase()).toBe('recording');

        capture.muted.set(true);
        TestBed.tick();
        microphone.endTalk();

        expect(microphone.phase()).toBe('idle');
        expect(capture.release).toHaveBeenCalled();
        expect(microphone.messageKey()).toBe('settings.speech.microphone.record.muted');
        expect(api.transcribe).not.toHaveBeenCalled();
      });

      it('names the missing microphone while the key is held and sends once when it is let go', async () => {
        storeChoice('LH-97D LED');
        unplugged();

        await holdKey();
        expect(microphone.phase()).toBe('recording');
        expect(microphone.messageKey()).toBe('settings.speech.microphone.device.missing');
        expect(microphone.messageParams()).toEqual({ name: 'LH-97D LED' });
        await vi.advanceTimersByTimeAsync(TalkKey.MIN_RECORDING_MS);
        microphone.endTalk();

        expect(api.transcribe).toHaveBeenCalledTimes(1);
      });

      it('keeps the hint on the missing microphone when a short tap of the key drops the recording', async () => {
        storeChoice('LH-97D LED');
        unplugged();

        await holdKey();
        microphone.endTalk();

        expect(microphone.phase()).toBe('idle');
        expect(microphone.messageKey()).toBe('settings.speech.microphone.device.missing');
        expect(api.transcribe).not.toHaveBeenCalled();
      });

      it('says both facts in one text for the held key when the chosen microphone is missing and the system default is muted', async () => {
        storeChoice('LH-97D LED');
        unplugged();
        mutedAtStart();

        await holdKey();
        microphone.endTalk();

        expect(microphone.phase()).toBe('idle');
        expect(microphone.messageKey()).toBe('settings.speech.microphone.device.missing-muted');
        expect(microphone.messageParams()).toEqual({ name: 'LH-97D LED' });
        expect(api.transcribe).not.toHaveBeenCalled();
      });

      it('never falls back to the system default when the key was let go before the missing microphone was reported', async () => {
        storeChoice('LH-97D LED');
        let report: (started: CaptureStart) => void = () => undefined;
        capture.start.mockImplementationOnce(() => new Promise<CaptureStart>((resolve) => (report = resolve)));
        preferences.talkMode.set(true);

        microphone.talk();
        microphone.endTalk();
        report('no-device');
        await vi.advanceTimersByTimeAsync(0);

        expect(capture.start.mock.calls.map((call) => call[0])).toEqual(['usb-1']);
        expect(microphone.phase()).toBe('idle');
        expect(microphone.messageKey()).toBeNull();
      });

      it('names the missing microphone for a tap on a phone, and ends that recording with both facts when it is muted later', async () => {
        storeChoice('LH-97D LED');
        unplugged();
        const handheld = phone();

        handheld.press();
        await vi.advanceTimersByTimeAsync(0);
        expect(handheld.phase()).toBe('recording');
        expect(handheld.messageKey()).toBe('settings.speech.microphone.device.missing');

        capture.muted.set(true);
        TestBed.tick();

        expect(handheld.phase()).toBe('idle');
        expect(handheld.messageKey()).toBe('settings.speech.microphone.device.missing-muted');
        expect(api.transcribe).not.toHaveBeenCalled();
      });

      it('ends a tap recording on a phone whose microphone is muted at the start, and sends nothing', async () => {
        mutedAtStart();
        const handheld = phone();

        handheld.press();
        await vi.advanceTimersByTimeAsync(0);
        TestBed.tick();

        expect(handheld.phase()).toBe('idle');
        expect(handheld.messageKey()).toBe('settings.speech.microphone.record.muted');
        expect(api.transcribe).not.toHaveBeenCalled();
      });
    });
  });

  it('sends exactly one transcription in the page language with the AI correction asked for when the second click ends the recording, and hands out the text', async () => {
    language.set('fr');
    await record();
    microphone.toggle();

    expect(microphone.phase()).toBe('sending');
    expect(api.transcribe).toHaveBeenCalledTimes(1);
    const [blob, lang, correct] = api.transcribe.mock.calls[0] as [Blob, string, boolean];
    expect(lang).toBe('fr');
    expect(correct).toBe(true);
    expect(blob.type).toBe('audio/wav');

    transcription.next({ correction: 'corrected', text: '  Quelles notes sont ouvertes ? ' });

    expect(heard).toEqual(['Quelles notes sont ouvertes ?']);
    expect(originals).toEqual([null]);
    expect(microphone.phase()).toBe('idle');
    expect(microphone.messageKey()).toBeNull();
  });

  it('hands out the text before the smoothing with the smoothed text, trimmed, and none when it is blank', async () => {
    await record();
    microphone.toggle();
    transcription.next({ correction: 'corrected', text: 'Zeig mir die Notizen.', beforeCleanup: ' Ähm, zeig mir die Notizen. ' });
    transcription = new Subject<TranscriptionResult>();

    await record();
    microphone.toggle();
    transcription.next({ correction: 'corrected', text: 'Zeig mir die Notizen.', beforeCleanup: '  ' });

    expect(heard).toEqual(['Zeig mir die Notizen.', 'Zeig mir die Notizen.']);
    expect(originals).toEqual(['Ähm, zeig mir die Notizen.', null]);
  });

  it('ignores a click while the permission is asked or the audio is sent', async () => {
    capture.start.mockImplementationOnce(() => new Promise<CaptureStart>(() => undefined));
    microphone.toggle();
    expect(microphone.phase()).toBe('starting');
    microphone.toggle();
    expect(capture.start).toHaveBeenCalledTimes(1);

    microphone.cancel();
    capture.start.mockResolvedValue('started');
    await record();
    microphone.toggle();
    microphone.toggle();
    expect(api.transcribe).toHaveBeenCalledTimes(1);
  });

  it('stops by itself after 30 seconds and sends', async () => {
    await record();

    await vi.advanceTimersByTimeAsync(29_999);
    expect(microphone.phase()).toBe('recording');
    await vi.advanceTimersByTimeAsync(1);

    expect(microphone.phase()).toBe('sending');
    expect(api.transcribe).toHaveBeenCalledTimes(1);
  });

  it('cancels without sending anything, also while sending, and ignores a late answer', async () => {
    await record();
    microphone.cancel();

    expect(microphone.phase()).toBe('idle');
    expect(capture.release).toHaveBeenCalled();
    expect(api.transcribe).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(60_000);
    expect(api.transcribe).not.toHaveBeenCalled();

    await record();
    microphone.toggle();
    microphone.cancel();
    transcription.next({ correction: 'corrected', text: 'late' });

    expect(heard).toEqual([]);
    expect(microphone.phase()).toBe('idle');
  });

  it('cancels when the page language changes and when the service ends', async () => {
    await record();
    language.set('en');
    TestBed.tick();

    expect(microphone.phase()).toBe('idle');
    expect(api.transcribe).not.toHaveBeenCalled();

    await record();
    TestBed.resetTestingModule();
    expect(capture.release).toHaveBeenCalled();
  });

  it('gives a hint for an empty text and hands out nothing', async () => {
    await record();
    microphone.toggle();
    transcription.next({ correction: 'corrected', text: '   ' });

    expect(heard).toEqual([]);
    expect(microphone.messageKey()).toBe('assistant.microphone.nothing-recognised');
    expect(microphone.phase()).toBe('idle');
  });

  it('clears the hint at the next recording', async () => {
    await record();
    microphone.toggle();
    transcription.next({ correction: 'corrected', text: '' });
    expect(microphone.messageKey()).not.toBeNull();

    await record();

    expect(microphone.messageKey()).toBeNull();
  });

  it.each([
    ['denied', 'settings.speech.microphone.record.denied'],
    ['no-device', 'settings.speech.microphone.record.no-device'],
    ['failed', 'settings.speech.microphone.record.failed'],
  ] as const)('shows the text for a microphone that fails with %s', async (failure, key) => {
    capture.start.mockResolvedValue(failure);

    await record();

    expect(microphone.messageKey()).toBe(key);
    expect(microphone.phase()).toBe('idle');
  });

  it('says nothing was recorded when the capture gives nothing', async () => {
    capture.stop.mockReturnValue(null);
    await record();
    microphone.toggle();

    expect(microphone.messageKey()).toBe('settings.speech.microphone.record.nothing');
    expect(api.transcribe).not.toHaveBeenCalled();
  });

  it('says the microphone is gone when it vanishes while recording, and sends nothing', async () => {
    await record();
    onLost();

    expect(microphone.messageKey()).toBe('settings.speech.microphone.record.lost');
    expect(microphone.phase()).toBe('idle');
    expect(api.transcribe).not.toHaveBeenCalled();
  });

  it('refuses a recording that is too large for the route, before anything is sent', async () => {
    capture.stop.mockReturnValue({ samples: new Float32Array(5_300_000), sampleRate: 16000, quiet: false });
    await record();
    microphone.toggle();

    expect(microphone.messageKey()).toBe('speech.error.too-large');
    expect(microphone.failures()).toBe(1);
    expect(api.transcribe).not.toHaveBeenCalled();
  });

  it.each([
    [409, null, 'speech.error.not-configured'],
    [429, null, 'speech.error.busy'],
    [502, { kind: 'Unreachable' }, 'speech.error.local-unreachable'],
    [0, null, 'errors.unreachable'],
  ])('shows the translated text for a transcription that failed with %s', async (status, body, key) => {
    await record();
    microphone.toggle();
    transcription.error(new HttpErrorResponse({ status, error: body }));

    expect(microphone.messageKey()).toBe(key);
    expect(microphone.failures()).toBe(1);
    expect(microphone.phase()).toBe('idle');
    expect(heard).toEqual([]);
  });

  it('shows no text for an error the app handles itself, and sends once', async () => {
    await record();
    microphone.toggle();
    transcription.error(new HttpErrorResponse({ ...APP_HANDLED_STATUS, error: APP_HANDLED_BODY }));

    expect(microphone.messageKey()).toBeNull();
    expect(microphone.failures()).toBe(1);
    expect(microphone.phase()).toBe('idle');
    expect(api.transcribe).toHaveBeenCalledTimes(1);
  });

  it('shows no text for a 401, the sign-in page takes over, and sends once', async () => {
    await record();
    microphone.toggle();
    transcription.error(new HttpErrorResponse({ status: 401 }));

    expect(microphone.messageKey()).toBeNull();
    expect(api.transcribe).toHaveBeenCalledTimes(1);
  });

  describe('local speech service not reachable', () => {
    const failTranscription = async (status: number, body: unknown): Promise<void> => {
      await record();
      microphone.toggle();
      transcription.error(new HttpErrorResponse({ status, error: body }));
    };

    it('offers the model choice when the local service did not answer the recording, and never sends it again', async () => {
      expect(microphone.localUnreachable()).toBe(false);

      await failTranscription(502, { kind: 'Unreachable' });
      await vi.advanceTimersByTimeAsync(60_000);

      expect(microphone.localUnreachable()).toBe(true);
      expect(microphone.messageKey()).toBe('speech.error.local-unreachable');
      expect(api.transcribe).toHaveBeenCalledTimes(1);
      expect(Object.keys(api)).toEqual(['status', 'transcribe']);
    });

    it('never calls transcribe with a cloud model after a local failure', async () => {
      await failTranscription(502, { kind: 'Unreachable' });
      await vi.advanceTimersByTimeAsync(60_000);

      expect(api.transcribe).toHaveBeenCalledTimes(1);
      expect(api.transcribe.mock.calls[0]).toHaveLength(3);
      expect(api.transcribe.mock.calls[0].slice(1)).toEqual(['de', true]);
      expect(api.status).not.toHaveBeenCalled();
    });

    it.each([
      [502, { kind: 'Refused' }],
      [502, { kind: 'BadAnswer' }],
      [502, { kind: 'CloudFailed' }],
      [409, { kind: 'CloudKeyMissing' }],
      [409, null],
      [429, null],
      [0, null],
      [APP_HANDLED_STATUS.status, APP_HANDLED_BODY],
    ])('offers no model choice for a transcription that failed with %s %o', async (status, body) => {
      await failTranscription(status, body);

      expect(microphone.localUnreachable()).toBe(false);
    });

    it('offers the model choice while the status says the local service does not answer, until it says otherwise', () => {
      microphone.refresh();
      statusAnswer.next({ engine: 'LocalStt', ready: false, reason: 'Unreachable', chosenModel: 'Ready' });
      expect(microphone.localUnreachable()).toBe(true);

      microphone.refresh();
      statusAnswer.next(READY);
      expect(microphone.localUnreachable()).toBe(false);

      microphone.refresh();
      statusAnswer.next({ engine: 'LocalStt', ready: false, reason: 'Unreachable', chosenModel: 'Ready' });
      microphone.refresh();
      statusAnswer.next({ engine: 'LocalStt', ready: false, reason: 'CloudKeyMissing', chosenModel: 'NotNeeded' });
      expect(microphone.localUnreachable()).toBe(false);

      microphone.refresh();
      statusAnswer.next({ engine: 'LocalStt', ready: false, reason: 'Refused', chosenModel: 'Ready' });
      expect(microphone.localUnreachable()).toBe(false);
    });

    it('drops the text of the hint with the mark once the status says otherwise, e.g. after a cloud model was chosen', async () => {
      await failTranscription(502, { kind: 'Unreachable' });
      expect(microphone.messageKey()).toBe('speech.error.local-unreachable');

      ready();

      expect(microphone.localUnreachable()).toBe(false);
      expect(microphone.messageKey()).toBeNull();
    });

    it('keeps another message when a status answers', async () => {
      await failTranscription(429, null);

      ready();

      expect(microphone.messageKey()).toBe('speech.error.busy');
    });

    it('drops the model choice when the next recording begins and when the message is cleared', async () => {
      await failTranscription(502, { kind: 'Unreachable' });
      expect(microphone.localUnreachable()).toBe(true);
      await record();
      expect(microphone.localUnreachable()).toBe(false);

      microphone.cancel();
      await failTranscription(502, { kind: 'Unreachable' });
      expect(microphone.localUnreachable()).toBe(true);
      microphone.clearMessage();
      expect(microphone.localUnreachable()).toBe(false);
      expect(microphone.messageKey()).toBeNull();
    });
  });

  describe('talk mode', () => {
    const talk = async (): Promise<void> => {
      microphone.talk();
      await vi.advanceTimersByTimeAsync(0);
    };

    it('is switched on and off by a press of the icon, without a recording', async () => {
      microphone.press();
      await vi.advanceTimersByTimeAsync(0);
      expect(microphone.talkMode()).toBe(true);

      microphone.press();
      await vi.advanceTimersByTimeAsync(0);
      expect(microphone.talkMode()).toBe(false);
      expect(capture.start).not.toHaveBeenCalled();
    });

    it('records with a press of the icon on a phone, which has no space bar', async () => {
      vi.spyOn(globalThis.navigator, 'userAgent', 'get').mockReturnValue('Mozilla/5.0 (Linux; Android 15) Mobile');
      const phone = TestBed.runInInjectionContext(() => new SpeechInputController());

      phone.press();
      await vi.advanceTimersByTimeAsync(0);

      expect(phone.talkModeOffered).toBe(false);
      expect(phone.phase()).toBe('recording');
      expect(preferences.switchTalkMode).not.toHaveBeenCalled();
      vi.restoreAllMocks();
    });

    it('stays off and says why when the microphone is refused', async () => {
      preferences.switchTalkMode.mockResolvedValue('denied');

      microphone.press();
      await vi.advanceTimersByTimeAsync(0);

      expect(microphone.talkMode()).toBe(false);
      expect(microphone.messageKey()).toBe('settings.speech.microphone.record.denied');
    });

    it('ends a running recording with a press of the icon and leaves the mode alone', async () => {
      preferences.talkMode.set(true);
      await record();

      microphone.press();

      expect(capture.stop).toHaveBeenCalledTimes(1);
      expect(microphone.talkMode()).toBe(true);
    });

    it('does not record on the key while the mode is off', async () => {
      await talk();

      expect(capture.start).not.toHaveBeenCalled();
    });

    it('records while the key is held, also through a pause, and sends once when it is let go', async () => {
      preferences.talkMode.set(true);
      await talk();
      blocks(LOUD, 10);
      blocks(0, 200);
      expect(microphone.phase()).toBe('recording');
      await vi.advanceTimersByTimeAsync(TalkKey.MIN_RECORDING_MS);

      microphone.endTalk();
      microphone.endTalk();

      expect(microphone.phase()).toBe('sending');
      expect(api.transcribe).toHaveBeenCalledTimes(1);
    });

    it('sends once what was said when the bar disappears while the key is held, and letting go changes nothing', async () => {
      preferences.talkMode.set(true);
      await talk();
      blocks(LOUD, 10);
      await vi.advanceTimersByTimeAsync(TalkKey.MIN_RECORDING_MS);

      microphone.endForHiddenBar();
      microphone.endTalk();

      expect(microphone.phase()).toBe('sending');
      expect(api.transcribe).toHaveBeenCalledTimes(1);
    });

    it('tells a running conversation that its bar is gone', () => {
      const flag = TestBed.inject(SpeechConversationFlagService);
      const leave = vi.fn();
      expect(microphone.conversationRuns()).toBe(false);
      flag.begin(vi.fn(), leave);
      expect(microphone.conversationRuns()).toBe(true);

      microphone.endForHiddenBar();

      expect(leave).toHaveBeenCalledOnce();
    });

    it('drops the recording when the key is let go before the microphone is open', async () => {
      preferences.talkMode.set(true);
      microphone.talk();
      microphone.endTalk();
      await vi.advanceTimersByTimeAsync(0);

      expect(microphone.phase()).toBe('idle');
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('drops a tap that ends a moment after the microphone opened', async () => {
      preferences.talkMode.set(true);
      await talk();
      await vi.advanceTimersByTimeAsync(TalkKey.MIN_RECORDING_MS - 1);
      microphone.endTalk();

      expect(microphone.phase()).toBe('idle');
      expect(capture.release).toHaveBeenCalled();
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('sends nothing when the recording was cancelled before the key is let go', async () => {
      preferences.talkMode.set(true);
      await talk();
      microphone.cancel();
      microphone.endTalk();

      expect(microphone.phase()).toBe('idle');
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('lets the pause end a recording of the icon again after one of the key', async () => {
      preferences.talkMode.set(true);
      await talk();
      await vi.advanceTimersByTimeAsync(TalkKey.MIN_RECORDING_MS);
      microphone.endTalk();
      transcription.next({ correction: 'corrected', text: 'Hallo' });
      await record();
      blocks(LOUD, 10);
      blocks(0, 200);

      expect(api.transcribe).toHaveBeenCalledTimes(2);
    });
  });

  describe('a microphone that follows a switch', () => {
    it('switches the talk mode on once the recognition is ready and records nothing', () => {
      ready();

      expect(microphone.follow(true)).toBe(true);

      expect(preferences.switchTalkMode).toHaveBeenCalledWith(true);
      expect(capture.start).not.toHaveBeenCalled();
    });

    it('leaves a talk mode that already has the wanted state', () => {
      ready();
      expect(microphone.follow(false)).toBe(false);
      preferences.talkMode.set(true);
      expect(microphone.follow(true)).toBe(false);
      expect(preferences.switchTalkMode).not.toHaveBeenCalled();
    });

    it('switches off as the click would, also while locked, and never during a recording', async () => {
      ready();
      preferences.talkMode.set(true);
      await record();
      expect(microphone.follow(false)).toBe(false);
      microphone.cancel();
      microphone.lockMicrophone(true);

      expect(microphone.follow(false)).toBe(true);
      expect(preferences.switchTalkMode).toHaveBeenCalledExactlyOnceWith(false);
    });

    it('does nothing without recognition, while locked or while another recording holds the microphone', () => {
      expect(microphone.follow(true)).toBe(false);
      ready();
      microphone.lockMicrophone(true);
      expect(microphone.microphoneLocked()).toBe(true);
      expect(microphone.follow(true)).toBe(false);
      microphone.lockMicrophone(false);
      expect(microphone.microphoneLocked()).toBe(false);
      capture.busy.mockReturnValue(true);
      expect(microphone.follow(true)).toBe(false);

      expect(preferences.switchTalkMode).not.toHaveBeenCalled();
    });

    it('shows no message when the microphone is refused', async () => {
      ready();
      preferences.switchTalkMode.mockResolvedValue('denied');

      microphone.follow(true);
      await vi.advanceTimersByTimeAsync(0);

      expect(microphone.messageKey()).toBeNull();
    });
  });

  describe('speech pause', () => {
    it('ends the recording after 1000 ms of silence once speech was heard, and only puts the text into the field', async () => {
      await record();
      blocks(LOUD, 3);
      blocks(QUIET, 7);
      expect(microphone.phase()).toBe('recording');

      blocks(QUIET, 1);

      expect(microphone.phase()).toBe('sending');
      expect(api.transcribe).toHaveBeenCalledTimes(1);
      transcription.next({ correction: 'corrected', text: 'Welche Notizen sind offen' });
      expect(heard).toEqual(['Welche Notizen sind offen']);
      expect(microphone.phase()).toBe('idle');
    });

    it('never ends a recording in which nobody spoke yet', async () => {
      await record();

      blocks(QUIET, 40);

      expect(microphone.phase()).toBe('recording');
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('ends a recording of a very quiet microphone after the pause too', async () => {
      ready();
      await record();

      blocks(0.00005, 8);
      blocks(0.006, 6);
      blocks(0.00005, 7);
      expect(microphone.phase()).toBe('recording');
      blocks(0.00005, 1);

      expect(microphone.phase()).toBe('sending');
    });

    it('uses the pause of this browser', async () => {
      preferences.pauseMs.set(2000);
      await record();
      blocks(LOUD, 1);
      blocks(QUIET, 15);
      expect(microphone.phase()).toBe('recording');

      blocks(QUIET, 1);

      expect(microphone.phase()).toBe('sending');
    });
  });

  describe('the correction outcome', () => {
    const answer = async (result: TranscriptionResult): Promise<void> => {
      transcription = new Subject<TranscriptionResult>();
      await record();
      microphone.toggle();
      transcription.next(result);
    };

    it('controller_emits_text_before_cleanup_and_correction', async () => {
      await answer({ text: 'Zeig mir die Notizen.', beforeCleanup: 'ähm zeig mir die notizen', correction: 'corrected' });

      expect(heard).toEqual(['Zeig mir die Notizen.']);
      expect(originals).toEqual(['ähm zeig mir die notizen']);
      expect(corrections).toEqual(['corrected']);
      expect(microphone.lastCorrection()).toBe('corrected');
      expect(microphone.uncorrected()).toBe(false);
    });

    it('controller_marks_uncorrected_for_timeout_and_error_not_for_skipped', async () => {
      expect(microphone.lastCorrection()).toBeNull();

      await answer({ text: 'eins', correction: 'uncorrected-timeout' });
      expect(microphone.uncorrected()).toBe(true);

      await answer({ text: 'zwei', correction: 'skipped' });
      expect(microphone.uncorrected()).toBe(false);

      await answer({ text: 'drei', correction: 'uncorrected-error' });
      expect(microphone.uncorrected()).toBe(true);

      expect(corrections).toEqual(['uncorrected-timeout', 'skipped', 'uncorrected-error']);
    });

    it('clears the mark when the next recording begins, and keeps no outcome for an empty text', async () => {
      await answer({ text: 'eins', correction: 'uncorrected-timeout' });
      expect(microphone.uncorrected()).toBe(true);

      await record();
      expect(microphone.lastCorrection()).toBeNull();
      expect(microphone.uncorrected()).toBe(false);
      microphone.toggle();
      transcription.next({ text: '  ', correction: 'uncorrected-error' });

      expect(microphone.lastCorrection()).toBeNull();
      expect(microphone.messageKey()).toBe('assistant.microphone.nothing-recognised');
    });

    it('controller_resetCorrection_clears_the_mark_after_the_app_sent_the_text_and_leaves_the_rest', async () => {
      await answer({ text: 'eins', correction: 'uncorrected-error' });
      expect(microphone.lastCorrection()).toBe('uncorrected-error');
      expect(microphone.uncorrected()).toBe(true);

      microphone.resetCorrection();

      expect(microphone.lastCorrection()).toBeNull();
      expect(microphone.uncorrected()).toBe(false);
      expect(microphone.phase()).toBe('idle');
    });
  });

  it('controller_calls_the_before_recording_hook_and_works_without_it', async () => {
    await record();
    expect(hooks.beforeRecording).toHaveBeenCalledTimes(1);
    microphone.cancel();

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        { provide: AudioCaptureService, useValue: capture },
        { provide: DataSpeechService, useValue: api },
        { provide: PreferenceStorageService, useValue: storage },
        { provide: LanguageService, useValue: { language } },
        { provide: SpeechInputPreferencesService, useValue: preferences },
        SpeechInputController,
      ],
    });
    const bare = TestBed.inject(SpeechInputController);

    bare.toggle();
    await vi.advanceTimersByTimeAsync(0);

    expect(bare.phase()).toBe('recording');
    expect(hooks.beforeRecording).toHaveBeenCalledTimes(1);
  });
  it('tells the voice of the app that the person works with speech once the microphone is used', async () => {
    ready();
    expect(TestBed.inject(SpeechUseService).used).toBe(false);

    await record();

    expect(TestBed.inject(SpeechUseService).used).toBe(true);
  });

  it('controller_stops_the_voice_before_a_recording_without_any_app_hook', async () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        { provide: AudioCaptureService, useValue: capture },
        { provide: DataSpeechService, useValue: api },
        { provide: PreferenceStorageService, useValue: storage },
        { provide: LanguageService, useValue: { language } },
        { provide: SpeechInputPreferencesService, useValue: preferences },
        { provide: SpeechOutputController, useValue: output },
        SpeechInputController,
      ],
    });
    capture.start.mockImplementationOnce(async () => {
      order.push('capture');
      return 'started';
    });
    const bare = TestBed.inject(SpeechInputController);

    bare.toggle();
    await vi.advanceTimersByTimeAsync(0);

    expect(order).toEqual(['stop voice', 'capture']);
    expect(bare.phase()).toBe('recording');
  });

  it('controller_runs_the_app_hook_after_stopping_the_voice', async () => {
    capture.start.mockImplementationOnce(async () => {
      order.push('capture');
      return 'started';
    });

    await record();

    expect(order).toEqual(['stop voice', 'hook', 'capture']);
  });

  it('stops the voice also when the talk mode starts a recording', async () => {
    preferences.talkMode.set(true);

    microphone.talk();
    await vi.advanceTimersByTimeAsync(0);

    expect(output.stop).toHaveBeenCalledTimes(1);
    expect(microphone.phase()).toBe('recording');
  });

  describe('speech interruption', () => {
    it('does not listen while the page locked the input, and listens again after it unlocked it', async () => {
      preferences.bargeIn.set(true);
      ready();
      microphone.lockMicrophone(true);
      await startReply();
      expect(capture.start).not.toHaveBeenCalled();

      microphone.lockMicrophone(false);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(0);

      expect(microphone.listening()).toBe(true);
    });

    it('ends a running listening when the page locks the input, so speech interrupts nothing', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      microphone.lockMicrophone(true);
      blocks(1, 100);

      expect(capture.release).toHaveBeenCalled();
      expect(microphone.listening()).toBe(false);
      expect(output.stop).not.toHaveBeenCalled();
      expect(microphone.phase()).toBe('idle');
    });

    it('gives up a recording whose permission is still being asked when the page locks the input', async () => {
      let answer: (result: CaptureStart) => void = () => undefined;
      capture.start.mockImplementationOnce(() => new Promise<CaptureStart>((resolve) => (answer = resolve)));
      ready();
      await record();

      microphone.lockMicrophone(true);
      answer('started');
      await vi.advanceTimersByTimeAsync(0);

      expect(microphone.phase()).toBe('idle');
    });

    it('begins no recording while the page locks the input: not by toggle, press or the talk key, and runs no hook', async () => {
      preferences.talkMode.set(true);
      ready();
      microphone.lockMicrophone(true);

      microphone.toggle();
      microphone.press();
      microphone.talk();
      await vi.advanceTimersByTimeAsync(0);

      expect(capture.start).not.toHaveBeenCalled();
      expect(hooks.beforeRecording).not.toHaveBeenCalled();
      expect(output.stop).not.toHaveBeenCalled();
      expect(microphone.phase()).toBe('idle');
    });

    it('lets a running recording go to its end while locked, and toggle ends it', async () => {
      ready();
      await record();
      microphone.lockMicrophone(true);
      expect(microphone.phase()).toBe('recording');

      microphone.toggle();

      expect(microphone.phase()).toBe('sending');
    });

    describe('in a hidden window', () => {
      let visibility: DocumentVisibilityState;
      const changeVisibility = (state: DocumentVisibilityState): void => {
        visibility = state;
        document.dispatchEvent(new Event('visibilitychange'));
      };

      beforeEach(() => {
        visibility = 'visible';
        Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => visibility });
        preferences.bargeIn.set(true);
        ready();
      });

      afterEach(() => {
        delete (document as unknown as Record<string, unknown>)['visibilityState'];
      });

      it('stops listening, so speech afterwards starts no recording', async () => {
        await startReply();
        expect(microphone.listening()).toBe(true);

        changeVisibility('hidden');

        expect(microphone.listening()).toBe(false);
        expect(capture.release).toHaveBeenCalledTimes(1);
        blocks(0.5, 40);
        expect(microphone.phase()).toBe('idle');
        expect(output.stop).not.toHaveBeenCalled();
      });

      it('does not open the microphone for a reply that begins while hidden', async () => {
        changeVisibility('hidden');

        await startReply();

        expect(capture.start).not.toHaveBeenCalled();
        expect(microphone.listening()).toBe(false);
      });
    });

    it('does not open the microphone while it is off, the default', async () => {
      ready();
      await startReply();

      expect(capture.start).not.toHaveBeenCalled();
    });

    it('does not listen while the recognition is not ready', async () => {
      preferences.bargeIn.set(true);
      await startReply();

      expect(capture.start).not.toHaveBeenCalled();
    });

    it('never asks for the microphone during a reply: without a permission given before, it does not listen', async () => {
      access.microphoneGranted.mockResolvedValue(false);
      preferences.bargeIn.set(true);
      ready();

      await startReply();

      expect(access.microphoneGranted).toHaveBeenCalledTimes(1);
      expect(capture.start).not.toHaveBeenCalled();
      expect(microphone.listening()).toBe(false);
    });

    it('does not disturb a recording that still waits for its permission (the profile test)', async () => {
      preferences.bargeIn.set(true);
      ready();
      starting = true;

      await startReply();

      expect(capture.start).not.toHaveBeenCalled();
      expect(capture.release).not.toHaveBeenCalled();
    });

    it('ignores an echo that peaks once and then stays under the raised threshold', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      onBlock(0.03, BLOCK_MS);
      blocks(ECHO, 20);

      expect(output.stop).not.toHaveBeenCalled();
      expect(microphone.listening()).toBe(true);
    });

    it('does not take a microphone that another recording holds', async () => {
      preferences.bargeIn.set(true);
      ready();
      capture.session.set(7);

      await startReply();

      expect(capture.start).not.toHaveBeenCalled();
    });

    it('listens during a spoken reply with a short rolling window, shows no level and sends nothing', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      expect(capture.start).toHaveBeenCalledWith(null, expect.any(Function), expect.any(Function), 0.8, expect.any(Function), true);
      expect(microphone.phase()).toBe('idle');
      expect(microphone.listening()).toBe(true);
      const onLevel = capture.start.mock.calls[0][1] as (bars: number) => void;
      onLevel(7);
      expect(microphone.level()).toBe(0);
      blocks(ECHO, 20);
      expect(output.stop).not.toHaveBeenCalled();
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('stops the voice after 400 ms of speech above the raised threshold and turns the listening into a normal recording', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      blocks(LOUD, 3);
      expect(output.stop).not.toHaveBeenCalled();
      blocks(LOUD, 1);

      expect(output.stop).toHaveBeenCalledTimes(1);
      expect(capture.keepAll).toHaveBeenCalledWith(30.8);
      expect(microphone.listening()).toBe(false);
      expect(capture.release).not.toHaveBeenCalled();
      expect(microphone.phase()).toBe('recording');
      TestBed.tick();
      expect(capture.release).not.toHaveBeenCalled();
      expect(api.transcribe).not.toHaveBeenCalled();

      blocks(QUIET, 8);

      expect(microphone.phase()).toBe('sending');
      expect(api.transcribe).toHaveBeenCalledTimes(1);
    });

    it('keeps listening through a short stall of the reply and closes 500 ms after it ended', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      output.answering.set(false);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(400);
      await startReply();
      await vi.advanceTimersByTimeAsync(1000);
      expect(capture.release).not.toHaveBeenCalled();
      expect(capture.start).toHaveBeenCalledTimes(1);
      expect(microphone.listening()).toBe(true);

      output.answering.set(false);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(499);
      expect(capture.release).not.toHaveBeenCalled();
      await vi.advanceTimersByTimeAsync(1);
      expect(capture.release).toHaveBeenCalledTimes(1);
      expect(microphone.listening()).toBe(false);
    });

    it('closes the microphone when the reply ends, when the switch goes off, and on cancel', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();
      output.answering.set(false);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(500);
      expect(capture.release).toHaveBeenCalledTimes(1);

      await startReply();
      preferences.bargeIn.set(false);
      TestBed.tick();
      expect(capture.release).toHaveBeenCalledTimes(2);

      preferences.bargeIn.set(true);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(0);
      microphone.cancel();
      expect(capture.release).toHaveBeenCalledTimes(3);
      expect(microphone.phase()).toBe('idle');
      expect(api.transcribe).not.toHaveBeenCalled();
    });

    it('gives exactly one normal recording when the owner clicks while the listening microphone is still being opened', async () => {
      let answerListen: (result: CaptureStart) => void = () => undefined;
      capture.start.mockImplementationOnce(() => new Promise<CaptureStart>((resolve) => (answerListen = resolve)));
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      await record();
      answerListen('cancelled');
      await vi.advanceTimersByTimeAsync(0);

      expect(capture.start).toHaveBeenCalledTimes(2);
      expect(capture.start).toHaveBeenLastCalledWith(null, expect.any(Function), expect.any(Function), 30, expect.any(Function), false);
      expect(capture.release).toHaveBeenCalledTimes(1);
      expect(microphone.phase()).toBe('recording');
    });

    it('leaves the microphone alone when another recording took it over before the reply ends', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();
      capture.session.set(99);
      expect(microphone.listening()).toBe(false);

      output.answering.set(false);
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(500);

      expect(capture.release).not.toHaveBeenCalled();
    });

    it('stops the voice, then runs the app hook, when speaking over a reply starts a recording', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      blocks(LOUD, 4);

      expect(order).toEqual(['stop voice', 'hook']);
      expect(microphone.phase()).toBe('recording');
    });

    it('lets a click during the listening start a normal recording', async () => {
      preferences.bargeIn.set(true);
      ready();
      await startReply();

      await record();

      expect(capture.start).toHaveBeenLastCalledWith(null, expect.any(Function), expect.any(Function), 30, expect.any(Function), false);
      expect(output.stop).toHaveBeenCalled();
      expect(microphone.phase()).toBe('recording');
    });
  });

  it('never listens for a speech interruption while a conversation mode runs', async () => {
    ready();
    preferences.bargeIn.set(true);
    TestBed.inject(SpeechConversationFlagService).begin(() => undefined);

    await startReply();

    expect(capture.start).not.toHaveBeenCalled();
  });

  it('ends a conversation mode before the person records', async () => {
    ready();
    const flag = TestBed.inject(SpeechConversationFlagService);
    const ender = vi.fn(() => flag.clear(ender));
    flag.begin(ender);

    await record();

    expect(ender).toHaveBeenCalled();
    expect(microphone.phase()).toBe('recording');
  });
});
