// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guards of the conversation mode: what may send a turn and what never does.
 */
import { HttpErrorResponse } from '@angular/common/http';
import { ErrorHandler, signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { KC_ERROR_HANDLED_BY_APP, KcShellBridgeService, PreferenceStorageService, UiLanguage } from '../../core';
import { KcFrontService } from '../../frame/outside/kc-front.service';
import { LanguageService } from '../../language';
import { APP_HANDLED_BODY, handledByTestApp } from '../../testing/handled-by-app.testing';
import { SpeechInputController } from '../input/speech-input.controller';
import { AudioCaptureService } from '../media/audio-capture.service';
import { SpeechPlaybackQueueService } from '../media/speech-playback-queue.service';
import { SpeechOutputController } from '../output/speech-output.controller';
import { AudioRecording } from '../shared/audio-recording.interface';
import { CaptureStart } from '../shared/capture-start.type';
import { DataSpeechService } from '../shared/data-speech.service';
import { MicrophoneRecordKeys } from '../shared/microphone-test-keys.constants';
import { SpeechErrorKeys } from '../shared/speech-error-keys.constants';
import { SpeechStatus } from '../shared/speech-status.interface';
import { TestPhase } from '../shared/test-phase.type';
import { TranscriptionResult } from '../shared/transcription-result.interface';
import { Conversation, ConversationKeys } from './conversation.constants';
import { KC_CONVERSATION_HOST } from './conversation-host.token';
import { ConversationTurn } from './conversation-turn.interface';
import { KcConversationController } from './conversation.controller';
import { SpeechConversationFlagService } from './speech-conversation-flag.service';

const RECORDING: AudioRecording = { samples: new Float32Array(1600).fill(0.1), sampleRate: 16000, quiet: false };
const LOCAL: SpeechStatus = { engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready', localRecognition: true };
const CLOUD: SpeechStatus = { engine: 'LocalStt', ready: true, reason: null, chosenModel: 'NotNeeded' };
const BLOCK_MS = 100;
const LOUD = 0.05;
const QUIET = 0.0001;

describe('KcConversationController', () => {
  let conversation: KcConversationController;
  let capture: {
    start: ReturnType<typeof vi.fn>;
    release: ReturnType<typeof vi.fn>;
    roll: ReturnType<typeof vi.fn>;
    keepAll: ReturnType<typeof vi.fn>;
    take: ReturnType<typeof vi.fn>;
    attempt: () => number;
    session: WritableSignal<number | null>;
    muted: WritableSignal<boolean>;
  };
  let output: {
    stop: ReturnType<typeof vi.fn>;
    prepare: ReturnType<typeof vi.fn>;
    speaking: WritableSignal<boolean>;
  };
  let input: {
    available: WritableSignal<boolean>;
    status: WritableSignal<SpeechStatus | null>;
    phase: WritableSignal<TestPhase>;
    microphoneLocked: WritableSignal<boolean>;
    cancel: ReturnType<typeof vi.fn>;
    refresh: ReturnType<typeof vi.fn>;
  };
  let generation: number;
  let playback: { keepOpen: ReturnType<typeof vi.fn>; prime: ReturnType<typeof vi.fn> };
  let api: { transcribe: ReturnType<typeof vi.fn> };
  let answers: Subject<TranscriptionResult>[];
  let cardOpen: WritableSignal<boolean>;
  let busy: WritableSignal<boolean>;
  let works: boolean;
  let sent: ConversationTurn[];
  let accepts: boolean;
  let breaks: Error | null;
  let handled: unknown[];
  let stopRun: ReturnType<typeof vi.fn>;
  let language: WritableSignal<UiLanguage>;
  let shell: ((message: { type: string }) => void)[];
  let visibility: DocumentVisibilityState;
  let onBlock: (rms: number, blockMs: number) => void;
  let onLost: () => void;

  const settle = async (ms = 0): Promise<void> => {
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(ms);
    TestBed.tick();
  };
  const blocks = (rms: number, ms: number): void => {
    for (let time = 0; time < ms; time += BLOCK_MS) onBlock(rms, BLOCK_MS);
  };
  const say = (ms = 1000): void => {
    blocks(LOUD, ms);
    blocks(QUIET, Conversation.UTTERANCE_PAUSE_MS);
  };
  const recognised = (text: string, index = answers.length - 1): void => {
    answers[index].next({ text, correction: 'skipped' });
    answers[index].complete();
  };
  const takeElsewhere = (): void => {
    generation++;
    capture.session.set(generation);
  };
  const flag = (): SpeechConversationFlagService => TestBed.inject(SpeechConversationFlagService);
  const pressEscape = (init: KeyboardEventInit = {}): void => {
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', ...init }));
  };
  const texts = (): string[] => sent.map((turn) => turn.text);
  const start = async (): Promise<void> => {
    expect(conversation.start()).toBe(true);
    await settle();
  };

  beforeEach(() => {
    vi.useFakeTimers();
    answers = [];
    sent = [];
    accepts = true;
    breaks = null;
    handled = [];
    works = true;
    generation = 0;
    shell = [];
    visibility = 'visible';
    vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
    language = signal<UiLanguage>('de');
    cardOpen = signal(false);
    busy = signal(false);
    stopRun = vi.fn(() => busy.set(false));
    capture = {
      start: vi.fn(
        async (
          _device: string | null,
          _onLevel: (bars: number) => void,
          lost: () => void,
          _seconds: number,
          block: (rms: number, blockMs: number) => void,
        ): Promise<CaptureStart> => {
          onBlock = block;
          onLost = lost;
          generation++;
          capture.session.set(generation);
          return 'started';
        },
      ),
      release: vi.fn(() => {
        generation++;
        capture.session.set(null);
        capture.muted.set(false);
      }),
      roll: vi.fn(),
      keepAll: vi.fn(),
      take: vi.fn(() => RECORDING),
      attempt: () => generation,
      session: signal<number | null>(null),
      muted: signal(false),
    };
    output = { stop: vi.fn(() => output.speaking.set(false)), prepare: vi.fn(), speaking: signal(false) };
    input = {
      available: signal(true),
      status: signal<SpeechStatus | null>(LOCAL),
      phase: signal<TestPhase>('idle'),
      microphoneLocked: signal(false),
      cancel: vi.fn(),
      refresh: vi.fn(),
    };
    playback = { keepOpen: vi.fn(), prime: vi.fn(() => true) };
    api = {
      transcribe: vi.fn(() => {
        const answer = new Subject<TranscriptionResult>();
        answers.push(answer);
        return answer;
      }),
    };
    TestBed.configureTestingModule({
      providers: [
        KcConversationController,
        {
          provide: KC_CONVERSATION_HOST,
          useValue: {
            cardOpen,
            busy,
            stopRun,
            send: (turn: ConversationTurn): boolean => {
              if (breaks !== null) throw breaks;
              if (!accepts) return false;
              sent.push(turn);
              busy.set(works);
              return true;
            },
          },
        },
        { provide: SpeechInputController, useValue: input },
        { provide: SpeechOutputController, useValue: output },
        { provide: SpeechPlaybackQueueService, useValue: playback },
        { provide: AudioCaptureService, useValue: capture },
        { provide: DataSpeechService, useValue: api },
        { provide: PreferenceStorageService, useValue: { read: () => null } },
        { provide: LanguageService, useValue: { language } },
        { provide: ErrorHandler, useValue: { handleError: (error: unknown) => handled.push(error) } },
        { provide: KC_ERROR_HANDLED_BY_APP, useValue: handledByTestApp },
        {
          provide: KcShellBridgeService,
          useValue: {
            onMessage: (listener: (message: { type: string }) => void) => {
              shell.push(listener);
              return () => undefined;
            },
          },
        },
      ],
    });
    conversation = TestBed.inject(KcConversationController);
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  describe('when the bar of the app is no longer on the screen', () => {
    const ended = (): void => {
      expect(conversation.state()).toBe('off');
      expect(conversation.messageKey()).toBe(ConversationKeys.ENDED_AWAY);
      expect(flag().active()).toBe(false);
      expect(capture.session()).toBeNull();
    };
    const staysOff = async (): Promise<void> => {
      const opened = capture.start.mock.calls.length;
      busy.set(false);
      output.speaking.set(false);
      await settle(Conversation.MAX_DURATION_MS);
      expect(capture.start).toHaveBeenCalledTimes(opened);
      ended();
    };

    it('ends once, closes the microphone and drops a sentence half said', async () => {
      await start();
      blocks(LOUD, 1000);

      flag().leave();
      flag().leave();
      await settle();

      ended();
      expect(playback.keepOpen.mock.calls.filter(([keep]) => keep === false)).toHaveLength(1);
      expect(api.transcribe).not.toHaveBeenCalled();
      expect(sent).toEqual([]);
      await staysOff();
    });

    it('sends nothing of a sentence that is just being recognised', async () => {
      await start();
      say();
      expect(api.transcribe).toHaveBeenCalledTimes(1);

      flag().leave();
      recognised('Wie wird das Wetter?');
      await settle();

      expect(sent).toEqual([]);
      await staysOff();
    });

    it('ends while the app works on an answer, without stopping that work', async () => {
      await start();
      say();
      recognised('Wie wird das Wetter?');
      await settle();
      expect(conversation.state()).toBe('thinking');

      flag().leave();

      expect(stopRun).not.toHaveBeenCalled();
      await staysOff();
    });

    it('ends while an answer is read aloud, and the voice ends with it', async () => {
      await start();
      output.speaking.set(true);
      await settle();
      output.stop.mockClear();

      flag().leave();

      expect(output.stop).toHaveBeenCalled();
      await staysOff();
    });
  });

  it('opens the audio in the click and listens', async () => {
    await start();

    expect(playback.keepOpen).toHaveBeenCalledWith(true);
    expect(playback.prime).toHaveBeenCalled();
    expect(conversation.state()).toBe('listening');
    expect(flag().active()).toBe(true);
    expect(input.refresh).toHaveBeenCalled();
  });

  it('opens the microphone only after the reopen delay when a voice was still speaking at the start', async () => {
    output.speaking.set(true);
    await start();
    expect(capture.start).not.toHaveBeenCalled();

    await settle(Conversation.REOPEN_DELAY_MS);

    expect(capture.start).toHaveBeenCalledTimes(1);
  });

  it('sends a sentence after the pause, without the AI correction and never to a cloud model, as heard and in the chosen language', async () => {
    await start();
    say();
    expect(conversation.state()).toBe('understanding');
    recognised('Wie spät ist es?');

    expect(api.transcribe.mock.calls[0].slice(1)).toEqual(['de', false, true]);
    expect(sent).toEqual([{ text: 'Wie spät ist es?', origin: 'Heard', language: 'de' }]);
    expect(conversation.state()).toBe('thinking');
    expect(capture.session()).toBeNull();
    expect(capture.take).toHaveBeenCalledWith((Conversation.UTTERANCE_PAUSE_MS - Conversation.SILENCE_PADDING_MS) / 1000);
  });

  it.each(['und dann', 'und dann...', 'und dann…'])('holds "%s" back until the long pause', async (text) => {
    await start();
    say();
    recognised(text);
    expect(sent).toEqual([]);

    blocks(QUIET, Conversation.OPEN_END_PAUSE_MS - Conversation.UTTERANCE_PAUSE_MS);

    expect(texts()).toEqual([text]);
  });

  it('joins what is said before the turn is sent', async () => {
    await start();
    say();
    recognised('Ich möchte');
    say();
    recognised('einen Termin.');

    expect(texts()).toEqual(['Ich möchte einen Termin.']);
  });

  it('does not send while the person goes on speaking', async () => {
    await start();
    say();
    blocks(LOUD, 500);
    recognised('Erstens.');

    expect(sent).toEqual([]);
  });

  it('never sends at the limit of a part', async () => {
    await start();
    blocks(LOUD, Conversation.MAX_PART_SECONDS * 1000 + BLOCK_MS);
    recognised('Ein langer Satz.');

    expect(api.transcribe).toHaveBeenCalledTimes(1);
    expect(sent).toEqual([]);
  });

  it('joins the parts of a long turn and sends them after the pause', async () => {
    await start();
    blocks(LOUD, Conversation.MAX_PART_SECONDS * 1000 + 5000);
    recognised('Ein langer');
    blocks(QUIET, Conversation.UTTERANCE_PAUSE_MS);
    recognised('Satz.');

    expect(texts()).toEqual(['Ein langer Satz.']);
  });

  it('drops a turn that reaches two minutes and ends with the reason, never sending it', async () => {
    await start();
    blocks(LOUD, Conversation.MAX_TURN_MS - BLOCK_MS);
    expect(conversation.state()).toBe('listening');

    blocks(LOUD, BLOCK_MS);
    recognised('Ein sehr langer Satz.');
    blocks(QUIET, Conversation.OPEN_END_PAUSE_MS);

    expect(sent).toEqual([]);
    expect(conversation.state()).toBe('off');
    expect(conversation.messageKey()).toBe(ConversationKeys.ENDED_TURN_LIMIT);
  });

  it('counts the pauses between the parts of a turn, but no quiet without a turn', async () => {
    await start();
    blocks(QUIET, Conversation.MAX_TURN_MS);
    expect(conversation.state()).toBe('listening');

    for (let time = 0; time < Conversation.MAX_TURN_MS; time += 1000) {
      say();
      recognised('und dann');
    }

    expect(sent).toEqual([]);
    expect(conversation.messageKey()).toBe(ConversationKeys.ENDED_TURN_LIMIT);
  });

  it.each(['', 'Ähm.', 'hm', 'uh, um'])('sends nothing for "%s"', async (text) => {
    await start();
    say();
    recognised(text);
    blocks(QUIET, Conversation.OPEN_END_PAUSE_MS);

    expect(sent).toEqual([]);
  });

  const leaves: [string, () => void, string | null][] = [
    ['the page is hidden', () => {
      visibility = 'hidden';
      document.dispatchEvent(new Event('visibilitychange'));
    }, ConversationKeys.ENDED_AWAY],
    ['the bar is folded', () => shell.forEach((listener) => listener({ type: 'folded' })), ConversationKeys.ENDED_AWAY],
    ['the person signs out', () => shell.forEach((listener) => listener({ type: 'signed-out' })), ConversationKeys.ENDED_SIGNED_OUT],
    ['the app leaves the front', () => TestBed.inject(KcFrontService).set(false), ConversationKeys.ENDED_AWAY],
    ['the page is left', () => window.dispatchEvent(new Event('pagehide')), ConversationKeys.ENDED_AWAY],
    ['the language changes', () => language.set('fr'), ConversationKeys.ENDED_LANGUAGE],
    ['another takes the microphone', () => takeElsewhere(), ConversationKeys.ENDED_TAKEN],
    ['the person records', () => flag().end(), ConversationKeys.ENDED_TAKEN],
    ['the microphone is muted', () => capture.muted.set(true), MicrophoneRecordKeys.MUTED],
    ['the microphone is lost', () => onLost(), MicrophoneRecordKeys.LOST],
    ['a cloud model is chosen', () => input.status.set(CLOUD), ConversationKeys.LOCAL_ONLY],
    ['the status cannot be read', () => input.status.set(null), SpeechErrorKeys.LOCAL_UNREACHABLE],
    ['the person switches it off', () => conversation.end(), null],
  ];

  it.each(leaves)('drops what was recorded, never sends it and says why when %s', async (_name, leave, reason) => {
    await start();
    say();
    recognised('und dann');
    say();
    blocks(LOUD, 500);

    leave();
    await settle(Conversation.OPEN_END_PAUSE_MS);
    answers[1].next({ text: 'Fertig.', correction: 'skipped' });
    blocks(QUIET, Conversation.OPEN_END_PAUSE_MS);

    expect(sent).toEqual([]);
    expect(conversation.state()).toBe('off');
    expect(conversation.messageKey()).toBe(reason);
    expect(flag().active()).toBe(false);
    expect(playback.keepOpen).toHaveBeenLastCalledWith(false);
  });

  it('sends nothing and frees the microphone when its place on the page is destroyed', async () => {
    await start();
    say();

    TestBed.resetTestingModule();
    recognised('Hallo.');

    expect(sent).toEqual([]);
    expect(capture.release).toHaveBeenCalled();
    expect(playback.keepOpen).toHaveBeenLastCalledWith(false);
  });

  it.each<[string, () => void]>([
    ['the app has left the front', () => TestBed.inject(KcFrontService).set(false)],
    ['the language has changed', () => language.set('fr')],
    ['a card has opened', () => cardOpen.set(true)],
  ])('does not send a text that arrives in the moment %s', async (_name, change) => {
    await start();
    say();

    change();
    recognised('Hallo.');
    await settle();

    expect(sent).toEqual([]);
    expect(capture.session()).toBeNull();
  });

  it('never takes a text of the last conversation into a new one', async () => {
    await start();
    say();
    conversation.end();
    await start();

    answers[0].next({ text: 'Alt.', correction: 'skipped' });
    blocks(QUIET, Conversation.OPEN_END_PAUSE_MS);

    expect(sent).toEqual([]);
    expect(conversation.state()).toBe('listening');
  });

  it.each<[string, SpeechStatus | null, string]>([
    ['a cloud model is chosen', CLOUD, ConversationKeys.LOCAL_ONLY],
    ['an older API does not say who recognises', { ...LOCAL, localRecognition: undefined }, ConversationKeys.LOCAL_ONLY],
    ['the status is not known', null, SpeechErrorKeys.LOCAL_UNREACHABLE],
  ])('does not start and says why when %s', (_name, status, reason) => {
    input.status.set(status);

    expect(conversation.start()).toBe(false);

    expect(conversation.messageKey()).toBe(reason);
    expect(conversation.state()).toBe('off');
    expect(capture.start).not.toHaveBeenCalled();
    expect(playback.keepOpen).not.toHaveBeenCalled();
  });

  it.each<TestPhase>(['starting', 'recording', 'sending'])('does not start over a dictation that is %s, and starts once it is done', async (phase) => {
    input.phase.set(phase);
    expect(conversation.start()).toBe(false);
    expect(input.cancel).not.toHaveBeenCalled();
    expect(conversation.messageKey()).toBe(ConversationKeys.DICTATION_PENDING);

    input.phase.set('idle');
    await start();

    expect(conversation.messageKey()).toBeNull();
  });

  it('says why when the microphone cannot be opened', async () => {
    capture.start.mockResolvedValueOnce('denied');
    await start();

    expect(conversation.state()).toBe('off');
    expect(conversation.messageKey()).toBe('settings.speech.microphone.record.denied');
  });

  it('ends when the microphone turns out to be muted while it opens', async () => {
    capture.start.mockImplementationOnce(async (): Promise<CaptureStart> => {
      generation++;
      await Promise.resolve();
      capture.session.set(generation);
      capture.muted.set(true);
      TestBed.tick();
      return 'started';
    });
    await start();

    expect(conversation.state()).toBe('off');
    expect(conversation.messageKey()).toBe(MicrophoneRecordKeys.MUTED);
  });

  it('leaves the microphone to the one who took it while it was still opening', async () => {
    let answer: (started: CaptureStart) => void = () => undefined;
    capture.start.mockImplementationOnce(() => {
      generation++;
      return new Promise<CaptureStart>((resolve) => (answer = resolve));
    });
    await start();

    takeElsewhere();
    await settle();
    answer('cancelled');
    await settle();

    expect(conversation.messageKey()).toBe(ConversationKeys.ENDED_TAKEN);
    expect(capture.release).not.toHaveBeenCalled();
    expect(capture.session()).toBe(generation);
  });

  it('keeps the audio open for the one of two conversations that started last', async () => {
    const other = TestBed.runInInjectionContext(() => new KcConversationController());
    await start();

    expect(other.start()).toBe(true);
    await settle();

    expect(conversation.state()).toBe('off');
    expect(conversation.messageKey()).toBe(ConversationKeys.ENDED_TAKEN);
    expect(other.state()).toBe('listening');
    expect(playback.keepOpen).toHaveBeenLastCalledWith(true);
    expect(flag().active()).toBe(true);
  });

  it('does not start while the app is not in front or the page is hidden', () => {
    visibility = 'hidden';
    expect(conversation.start()).toBe(false);
    visibility = 'visible';
    TestBed.inject(KcFrontService).set(false);
    expect(conversation.start()).toBe(false);
  });

  it('keeps the microphone closed while the app thinks and speaks, and opens it a moment later', async () => {
    await start();
    say();
    recognised('Hallo.');
    expect(conversation.state()).toBe('thinking');
    output.speaking.set(true);
    await settle();
    expect(conversation.state()).toBe('speaking');
    busy.set(false);
    await settle(1000);
    expect(capture.start).toHaveBeenCalledTimes(1);

    output.speaking.set(false);
    await settle(Conversation.REOPEN_DELAY_MS - 1);
    expect(capture.start).toHaveBeenCalledTimes(1);
    await settle(1);

    expect(capture.start).toHaveBeenCalledTimes(2);
    expect(conversation.state()).toBe('listening');
  });

  it('waits for the click while a card is open and drops what was said before it opened', async () => {
    await start();
    say();
    recognised('und dann');

    cardOpen.set(true);
    await settle(Conversation.OPEN_END_PAUSE_MS);
    expect(conversation.state()).toBe('awaiting-click');
    expect(capture.session()).toBeNull();

    cardOpen.set(false);
    await settle(Conversation.REOPEN_DELAY_MS);
    blocks(QUIET, Conversation.OPEN_END_PAUSE_MS);

    expect(sent).toEqual([]);
    expect(conversation.state()).toBe('listening');
  });

  it('listens again when a run ends without a spoken answer', async () => {
    await start();
    say();
    recognised('Hallo.');
    await settle(Conversation.IDLE_END_MS);
    expect(conversation.state()).toBe('thinking');

    busy.set(false);
    await settle();
    await settle(Conversation.REOPEN_DELAY_MS);

    expect(conversation.state()).toBe('listening');
    expect(capture.start).toHaveBeenCalledTimes(2);
  });

  it('listens again when the app took a turn but works on nothing', async () => {
    works = false;
    await start();
    say();
    recognised('Hallo.');
    await settle(Conversation.REOPEN_DELAY_MS);

    expect(texts()).toEqual(['Hallo.']);
    expect(conversation.state()).toBe('listening');
    expect(capture.start).toHaveBeenCalledTimes(2);
  });

  it('keeps the microphone closed while the app works on after the click', async () => {
    await start();
    say();
    recognised('Hallo.');
    cardOpen.set(true);
    await settle();
    cardOpen.set(false);
    await settle(Conversation.REOPEN_DELAY_MS);

    expect(conversation.state()).toBe('thinking');
    expect(capture.start).toHaveBeenCalledTimes(1);
  });

  it.each<[string, () => WritableSignal<boolean>]>([
    ['the app works on a typed question', () => busy],
    ['the page locks the microphone', () => input.microphoneLocked],
  ])('opens no microphone while %s, also when it is switched on then', async (_name, reason) => {
    reason().set(true);
    await start();
    await settle(Conversation.REOPEN_DELAY_MS);
    expect(conversation.state()).toBe('thinking');
    expect(capture.start).not.toHaveBeenCalled();

    reason().set(false);
    await settle();
    await settle(Conversation.REOPEN_DELAY_MS);

    expect(conversation.state()).toBe('listening');
  });

  const stops: [string, () => void][] = [
    ['stop', () => conversation.stopAnswer()],
    ['Escape', () => pressEscape()],
  ];

  it.each(stops)('ends voice and answer on %s and listens on', async (_name, stop) => {
    await start();
    say();
    recognised('Hallo.');
    output.speaking.set(true);
    await settle();
    output.stop.mockClear();

    stop();
    expect(stopRun).toHaveBeenCalledTimes(1);
    expect(output.stop).toHaveBeenCalled();
    await settle(Conversation.REOPEN_DELAY_MS);

    expect(conversation.state()).toBe('listening');
    expect(capture.start).toHaveBeenCalledTimes(2);
    expect(playback.keepOpen).toHaveBeenLastCalledWith(true);
  });

  it.each(stops)('drops what was not sent yet on %s', async (_name, stop) => {
    await start();
    say();
    recognised('und dann');

    stop();
    await settle(Conversation.REOPEN_DELAY_MS);
    blocks(QUIET, Conversation.OPEN_END_PAUSE_MS);

    expect(sent).toEqual([]);
    expect(stopRun).not.toHaveBeenCalled();
    expect(conversation.state()).toBe('listening');
  });

  it('leaves Escape to an input method that is composing', async () => {
    await start();
    say();
    recognised('Hallo.');

    pressEscape({ isComposing: true });

    expect(stopRun).not.toHaveBeenCalled();
    expect(conversation.state()).toBe('thinking');
  });

  it('ends voice, answer and mode with its own switch', async () => {
    await start();
    say();
    recognised('Hallo.');

    conversation.end();

    expect(stopRun).toHaveBeenCalled();
    expect(output.stop).toHaveBeenCalled();
    expect(conversation.state()).toBe('off');
  });

  it('ends and says why when the app fails to send, and hands its error on', async () => {
    breaks = new Error('no answer');
    await start();
    say();
    recognised('Hallo.');
    await settle(Conversation.REOPEN_DELAY_MS);

    expect(conversation.state()).toBe('off');
    expect(conversation.messageKey()).toBe(ConversationKeys.SEND_REFUSED);
    expect(handled).toEqual([breaks]);
    expect(capture.session()).toBeNull();
    expect(flag().active()).toBe(false);
  });

  it('drops a turn the app cannot send and listens again', async () => {
    accepts = false;
    await start();
    say();
    recognised('Hallo.');
    await settle(Conversation.REOPEN_DELAY_MS);

    expect(conversation.messageKey()).toBe(ConversationKeys.SEND_REFUSED);
    expect(conversation.state()).toBe('listening');
  });

  it('ends after two minutes without recognised words', async () => {
    await start();
    await settle(Conversation.IDLE_END_MS);

    expect(conversation.state()).toBe('off');
    expect(conversation.messageKey()).toBe(ConversationKeys.ENDED_IDLE);
  });

  it('ends after 30 minutes at the latest', async () => {
    await start();
    cardOpen.set(true);
    await settle(Conversation.MAX_DURATION_MS);

    expect(conversation.messageKey()).toBe(ConversationKeys.ENDED_LIMIT);
  });

  it.each<[string, HttpErrorResponse, string]>([
    ['fails', new HttpErrorResponse({ status: 429 }), 'speech.error.busy'],
    ['is refused because a cloud model was chosen meanwhile', new HttpErrorResponse({ status: 409, error: { kind: 'LocalOnly' } }), ConversationKeys.LOCAL_ONLY],
    ['finds the person signed out', new HttpErrorResponse({ status: 401 }), ConversationKeys.ENDED_RECOGNITION],
    ['fails in a way the app handles itself', new HttpErrorResponse({ status: 403, error: APP_HANDLED_BODY }), ConversationKeys.ENDED_RECOGNITION],
  ])('ends without sending and says why when the recognition %s', async (_name, failure, reason) => {
    await start();
    say();
    answers[0].error(failure);

    expect(conversation.state()).toBe('off');
    expect(conversation.messageKey()).toBe(reason);
    expect(sent).toEqual([]);
  });
});
