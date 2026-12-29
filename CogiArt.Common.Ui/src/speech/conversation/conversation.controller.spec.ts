// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guards of the conversation mode: what may send a turn and what never does.
 */
import { HttpErrorResponse } from '@angular/common/http';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { KC_ERROR_HANDLED_BY_APP, KcShellBridgeService, PreferenceStorageService, UiLanguage } from '../../core';
import { KcFrontService } from '../../frame/outside/kc-front.service';
import { LanguageService } from '../../language';
import { handledByTestApp } from '../../testing/handled-by-app.testing';
import { SpeechInputController } from '../input/speech-input.controller';
import { AudioCaptureService } from '../media/audio-capture.service';
import { SpeechPlaybackQueueService } from '../media/speech-playback-queue.service';
import { SpeechOutputController } from '../output/speech-output.controller';
import { AudioRecording } from '../shared/audio-recording.interface';
import { CaptureStart } from '../shared/capture-start.type';
import { DataSpeechService } from '../shared/data-speech.service';
import { SpeechAnswerEvent } from '../shared/speech-answer-event.type';
import { TranscriptionResult } from '../shared/transcription-result.interface';
import { Conversation, ConversationKeys } from './conversation.constants';
import { KC_CONVERSATION_HOST } from './conversation-host.token';
import { ConversationTurn } from './conversation-turn.interface';
import { KcConversationController } from './conversation.controller';
import { SpeechConversationFlagService } from './speech-conversation-flag.service';

const RECORDING: AudioRecording = { samples: new Float32Array(1600).fill(0.1), sampleRate: 16000, quiet: false };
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
    session: WritableSignal<number | null>;
    muted: WritableSignal<boolean>;
  };
  let output: {
    stop: ReturnType<typeof vi.fn>;
    prepare: ReturnType<typeof vi.fn>;
    speaking: WritableSignal<boolean>;
    answerEvents: Subject<SpeechAnswerEvent>;
  };
  let playback: { keepOpen: ReturnType<typeof vi.fn>; prime: ReturnType<typeof vi.fn> };
  let api: { transcribe: ReturnType<typeof vi.fn> };
  let answers: Subject<TranscriptionResult>[];
  let cardOpen: WritableSignal<boolean>;
  let sent: ConversationTurn[];
  let accepts: boolean;
  let stopRun: ReturnType<typeof vi.fn>;
  let language: WritableSignal<UiLanguage>;
  let shell: ((message: { type: string }) => void)[];
  let visibility: DocumentVisibilityState;
  let onBlock: (rms: number, blockMs: number) => void;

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
    shell = [];
    visibility = 'visible';
    vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
    language = signal<UiLanguage>('de');
    cardOpen = signal(false);
    stopRun = vi.fn();
    capture = {
      start: vi.fn(
        async (
          _device: string | null,
          _onLevel: (bars: number) => void,
          _onLost: () => void,
          _seconds: number,
          block: (rms: number, blockMs: number) => void,
        ): Promise<CaptureStart> => {
          onBlock = block;
          capture.session.set((capture.session() ?? 0) + 1);
          return 'started';
        },
      ),
      release: vi.fn(() => capture.session.set(null)),
      roll: vi.fn(),
      keepAll: vi.fn(),
      take: vi.fn(() => RECORDING),
      session: signal<number | null>(null),
      muted: signal(false),
    };
    output = { stop: vi.fn(), prepare: vi.fn(), speaking: signal(false), answerEvents: new Subject<SpeechAnswerEvent>() };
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
        { provide: KC_CONVERSATION_HOST, useValue: { cardOpen, stopRun, send: (turn: ConversationTurn) => accepts && sent.push(turn) > 0 } },
        { provide: SpeechInputController, useValue: { available: signal(true), cancel: vi.fn() } },
        { provide: SpeechOutputController, useValue: output },
        { provide: SpeechPlaybackQueueService, useValue: playback },
        { provide: AudioCaptureService, useValue: capture },
        { provide: DataSpeechService, useValue: api },
        { provide: PreferenceStorageService, useValue: { read: () => null } },
        { provide: LanguageService, useValue: { language } },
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

  it('opens the audio in the click and listens', async () => {
    await start();

    expect(playback.keepOpen).toHaveBeenCalledWith(true);
    expect(playback.prime).toHaveBeenCalled();
    expect(conversation.state()).toBe('listening');
    expect(TestBed.inject(SpeechConversationFlagService).active()).toBe(true);
  });

  it('sends a sentence after the pause, without the AI correction, as heard and in the chosen language', async () => {
    await start();
    say();
    expect(conversation.state()).toBe('understanding');
    recognised('Wie spät ist es?');

    expect(api.transcribe.mock.calls[0].slice(1)).toEqual(['de']);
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

  it.each(['', 'Ähm.', 'hm', 'uh, um'])('sends nothing for "%s"', async (text) => {
    await start();
    say();
    recognised(text);
    blocks(QUIET, Conversation.OPEN_END_PAUSE_MS);

    expect(sent).toEqual([]);
  });

  const leaves: [string, () => void][] = [
    ['the page is hidden', () => {
      visibility = 'hidden';
      document.dispatchEvent(new Event('visibilitychange'));
    }],
    ['the bar is folded', () => shell.forEach((listener) => listener({ type: 'folded' }))],
    ['the person signs out', () => shell.forEach((listener) => listener({ type: 'signed-out' }))],
    ['the app leaves the front', () => TestBed.inject(KcFrontService).set(false)],
    ['the page is left', () => window.dispatchEvent(new Event('pagehide'))],
    ['the language changes', () => language.set('fr')],
    ['another takes the microphone', () => capture.session.set(99)],
    ['the button is pressed', () => conversation.stop()],
    ['Escape is pressed', () => document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))],
  ];

  it.each(leaves)('drops what was recorded and never sends it when %s', async (_name, leave) => {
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
    expect(TestBed.inject(SpeechConversationFlagService).active()).toBe(false);
    expect(playback.keepOpen).toHaveBeenLastCalledWith(false);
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
    output.answerEvents.next({ kind: 'begin' });
    output.speaking.set(true);
    await settle();
    expect(conversation.state()).toBe('speaking');
    output.answerEvents.next({ kind: 'end' });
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

  it('ends voice and run on stop', async () => {
    await start();
    say();
    recognised('Hallo.');

    conversation.stop();

    expect(stopRun).toHaveBeenCalled();
    expect(output.stop).toHaveBeenCalled();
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

  it('ends without sending when the recognition fails', async () => {
    await start();
    say();
    answers[0].error(new HttpErrorResponse({ status: 500 }));

    expect(conversation.state()).toBe('off');
    expect(conversation.messageKey()).not.toBeNull();
    expect(sent).toEqual([]);
  });
});
