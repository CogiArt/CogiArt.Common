// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject, throwError } from 'rxjs';
import { SpeechUseService } from '../shared/speech-use.service';
import { KC_ERROR_HANDLED_BY_APP, KC_SPOKEN_TOKEN_PREFIXES, KcShellBridgeService, KcShellHostService, UiLanguage } from '../../core';
import { LanguageService } from '../../language';
import { SpeechSettingsRevisionService } from '../settings/speech-settings-revision.service';
import { DataSpeechService } from '../shared/data-speech.service';
import { SpeechAnswerEvent } from '../shared/speech-answer-event.type';
import { SpeechOutput } from '../shared/speech-output.constants';
import { SpeechReadOptions } from '../shared/speech-read-options.interface';
import { SpeechSettings } from '../shared/speech-settings.interface';
import { VoiceStatus } from '../shared/voice-status.interface';
import { FakeAudioContext, installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { SpeechPlaybackQueueService } from '../media/speech-playback-queue.service';
import { SpeechOutputController } from './speech-output.controller';
import { APP_HANDLED_BODY, APP_HANDLED_STATUS, handledByTestApp } from '../../testing/handled-by-app.testing';

const READY: VoiceStatus = { ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' };
const SENTENCE_ONE = 'Das ist der erste ganze Satz. ';
const SENTENCE_TWO = 'Das ist der zweite ganze Satz. ';
const AUDIO = (): ArrayBuffer => new Uint8Array([1, 2, 3, 4]).buffer;

const GREETING: SpeechReadOptions = { needsSpokenReplies: true, endsWhenAnswerBegins: false };
const EXPLANATION: SpeechReadOptions = { needsSpokenReplies: false, endsWhenAnswerBegins: false };
const MESSAGE: SpeechReadOptions = { needsSpokenReplies: true, endsWhenAnswerBegins: true };

interface Call {
  readonly text: string;
  readonly language: UiLanguage;
  readonly answer: Subject<ArrayBuffer | null>;
}

describe('SpeechOutputController', () => {
  let speech: SpeechOutputController;
  let language: WritableSignal<UiLanguage>;
  let calls: Call[];
  let statusAnswer: Subject<VoiceStatus>;
  let synthesize: ReturnType<typeof vi.fn>;
  let settings: ReturnType<typeof vi.fn>;
  let updateSettings: ReturnType<typeof vi.fn>;
  let setSpokenReplies: ReturnType<typeof vi.fn>;
  let settingsAnswer: Subject<SpeechSettings>;
  let updateAnswer: Subject<void>;
  let hosted: boolean;
  let folded: ((message: { type: string }) => void)[];

  const settle = async (): Promise<void> => {
    await vi.advanceTimersByTimeAsync(0);
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(0);
  };
  const enable = (status: VoiceStatus = READY): void => {
    speech.refresh();
    statusAnswer.next(status);
  };
  const say = async (...texts: string[]): Promise<void> => {
    speech.answer({ kind: 'begin' });
    for (const text of texts) speech.answer({ kind: 'text', text });
    await settle();
  };
  const play = async (call: Call): Promise<void> => {
    call.answer.next(AUDIO());
    await settle();
  };
  const context = (): FakeAudioContext => FakeAudioContext.instances[0];
  const statusAsked: boolean[] = [];

  const configure = (tokenPrefixes: readonly string[] = []): void => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: DataSpeechService,
          useValue: {
            voiceStatus: (background?: boolean) => (statusAsked.push(background === true), statusAnswer.asObservable()),
            synthesize,
            settings,
            updateSettings,
            setSpokenReplies,
          },
        },
        { provide: LanguageService, useValue: { language } },
        { provide: KC_SPOKEN_TOKEN_PREFIXES, useValue: tokenPrefixes },
        { provide: KC_ERROR_HANDLED_BY_APP, useValue: handledByTestApp },
        { provide: KcShellHostService, useValue: { isHosted: () => hosted } },
        {
          provide: KcShellBridgeService,
          useValue: {
            onMessage: (listener: (message: { type: string }) => void) => {
              folded.push(listener);
              return () => undefined;
            },
          },
        },
      ],
    });
    speech = TestBed.inject(SpeechOutputController);
  };

  beforeEach(() => {
    vi.useFakeTimers();
    installAudio();
    hosted = false;
    folded = [];
    calls = [];
    language = signal<UiLanguage>('de');
    statusAnswer = new Subject<VoiceStatus>();
    settingsAnswer = new Subject<SpeechSettings>();
    updateAnswer = new Subject<void>();
    synthesize = vi.fn((text: string, lang: UiLanguage) => {
      const answer = new Subject<ArrayBuffer | null>();
      calls.push({ text, language: lang, answer });
      return answer.asObservable();
    });
    settings = vi.fn(() => {
      settingsAnswer = new Subject<SpeechSettings>();
      return settingsAnswer.asObservable();
    });
    updateSettings = vi.fn(() => {
      updateAnswer = new Subject<void>();
      return updateAnswer.asObservable();
    });
    setSpokenReplies = vi.fn(() => {
      updateAnswer = new Subject<void>();
      return updateAnswer.asObservable();
    });
    configure();
  });

  afterEach(() => {
    speech.stop();
    removeAudio();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  describe('when it is switched off or the voice is not ready', () => {
    it('opens no audio and asks for no speech', async () => {
      enable({ ...READY, spokenReplies: false });
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.enabled()).toBe(false);
      expect(FakeAudioContext.instances).toEqual([]);
      expect(synthesize).not.toHaveBeenCalled();
    });

    it.each([[{ ...READY, ready: false, reason: 'VoiceNotInstalled' }], [null]])('stays silent for the status %j', async (status) => {
      speech.refresh();
      if (status === null) statusAnswer.error(new Error('no answer'));
      else statusAnswer.next(status);
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.enabled()).toBe(false);
      expect(synthesize).not.toHaveBeenCalled();
    });

    it.each([
      ['ModelsInstalling', 'speech.models.installing'],
      ['ModelsInstallRetrying', 'speech.models.retrying'],
    ])('gives the calm hint for %s, asks the voice again and speaks once the models are there', async (reason, key) => {
      enable({ ...READY, ready: false, reason });
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.failureKey()).toBe(key);
      expect(speech.refreshing()).toBe(true);
      expect(synthesize).not.toHaveBeenCalled();

      statusAnswer.next(READY);
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.failureKey()).toBeNull();
      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim()]);
    });

    it.each([
      ['VoiceNotInstalled', 'speech.voice-error.voice-not-installed'],
      ['NoLocalService', 'speech.voice-error.no-local-service'],
      ['Unreachable', 'speech.voice-error.unreachable'],
    ])('gives the quiet hint for %s once per session, and it goes away with the next question', async (reason, key) => {
      TestBed.inject(SpeechUseService).note();
      enable({ ...READY, ready: false, reason });
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.failureKey()).toBe(key);
      expect(synthesize).not.toHaveBeenCalled();
      expect(FakeAudioContext.instances).toEqual([]);

      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.failureKey()).toBeNull();
      expect(synthesize).not.toHaveBeenCalled();
    });

    it('stays silent when the person has neither used the microphone nor the switch and the voice was never ready', () => {
      enable({ ...READY, ready: false, reason: 'Unreachable' });
      speech.prepare();

      expect(speech.failureKey()).toBeNull();
    });

    it('gives the hint after the microphone was used, which an earlier silent question did not use up', () => {
      enable({ ...READY, ready: false, reason: 'Unreachable' });
      speech.prepare();
      TestBed.inject(SpeechUseService).note();
      speech.prepare();

      expect(speech.failureKey()).toBe('speech.voice-error.unreachable');
    });

    it('gives the hint to a person who switched spoken replies on themselves', () => {
      enable({ ...READY, ready: false, reason: 'Unreachable' });
      speech.setMuted(false).subscribe();
      updateAnswer.next();
      statusAnswer.next({ ...READY, ready: false, reason: 'Unreachable' });
      speech.prepare();

      expect(speech.failureKey()).toBe('speech.voice-error.unreachable');
    });

    it('gives the hint when the voice was ready once in this session', () => {
      enable(READY);
      enable({ ...READY, ready: false, reason: 'Unreachable' });
      speech.prepare();

      expect(speech.failureKey()).toBe('speech.voice-error.unreachable');
    });
    it('gives no hint when speech itself is switched off, where spoken replies may still be on by default', () => {
      enable({ ...READY, ready: false, reason: 'NotConfigured' });
      speech.prepare();

      expect(speech.failureKey()).toBeNull();
    });

    it('gives the quiet hint only once even when the reason changes in the same session', () => {
      TestBed.inject(SpeechUseService).note();
      enable({ ...READY, ready: false, reason: 'Unreachable' });
      speech.prepare();
      enable({ ...READY, ready: false, reason: 'VoiceNotInstalled' });
      speech.prepare();

      expect(speech.failureKey()).toBeNull();
    });

    it('gives no quiet hint when spoken replies are off or the state of the voice is not known', () => {
      enable({ ...READY, ready: false, reason: 'VoiceNotInstalled', spokenReplies: false });
      speech.prepare();
      expect(speech.failureKey()).toBeNull();

      speech.refresh();
      statusAnswer.error(new Error('no answer'));
      speech.prepare();
      expect(speech.failureKey()).toBeNull();
    });

    it('still gives the quiet hint once after the calm install hint was shown', () => {
      TestBed.inject(SpeechUseService).note();
      enable({ ...READY, ready: false, reason: 'ModelsInstalling' });
      speech.prepare();
      expect(speech.failureKey()).toBe('speech.models.installing');

      statusAnswer.next({ ...READY, ready: false, reason: 'VoiceNotInstalled' });
      speech.prepare();
      expect(speech.failureKey()).toBe('speech.voice-error.voice-not-installed');
    });

    it('asks again quietly: no loading state, and a failed answer keeps the state it had', () => {
      enable({ ...READY, ready: false, reason: 'ModelsInstalling' });
      statusAnswer = new Subject<VoiceStatus>();

      speech.refreshQuietly();
      expect(speech.refreshing()).toBe(false);
      statusAnswer.error(new Error('no answer'));
      expect(speech.status()?.reason).toBe('ModelsInstalling');
    });

    it('marks only the quiet question as a background request', () => {
      enable(READY);
      statusAsked.length = 0;

      speech.refresh();
      speech.refreshQuietly();

      expect(statusAsked).toEqual([false, true]);
    });

    it('takes the answer of a quiet question', () => {
      enable({ ...READY, ready: false, reason: 'ModelsInstalling' });
      statusAnswer = new Subject<VoiceStatus>();

      speech.refreshQuietly();
      statusAnswer.next(READY);

      expect(speech.status()).toEqual(READY);
      expect(speech.refreshing()).toBe(false);
    });

    it('gives no hint while the models are installed when spoken replies are off', () => {
      enable({ ...READY, ready: false, reason: 'ModelsInstalling', spokenReplies: false });
      speech.prepare();

      expect(speech.failureKey()).toBeNull();
      expect(speech.refreshing()).toBe(false);
    });

    it('speaks nothing before the first question: events without prepare are ignored', async () => {
      enable();
      await say(SENTENCE_ONE + 'Rest');

      expect(synthesize).not.toHaveBeenCalled();
    });
  });

  describe('when it speaks', () => {
    beforeEach(() => enable());

    it('opens the audio in prepare, before any text', () => {
      speech.prepare();

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().resume).toHaveBeenCalled();
      expect(synthesize).not.toHaveBeenCalled();
    });

    it('sends the sentences in order with the page language and plays them in that order', async () => {
      language.set('fr');
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'Und ein Rest');

      expect(calls.map((call) => [call.text, call.language])).toEqual([[SENTENCE_ONE.trim(), 'fr']]);

      await play(calls[0]);
      expect(context().sources).toHaveLength(1);
      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim(), SENTENCE_TWO.trim()]);

      await play(calls[1]);
      context().sources[0].onended?.();
      await vi.advanceTimersByTimeAsync(SpeechOutput.SENTENCE_GAP_MS);
      expect(context().sources).toHaveLength(2);
    });

    it('asks for the next sentence only after the decoded one started, never two at once', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      await play(calls[0]);

      expect(calls).toHaveLength(2);
      expect(speech.speaking()).toBe(true);

      await play(calls[1]);
      expect(context().sources).toHaveLength(1);
      expect(speech.speaking()).toBe(true);
      expect(speech.answering()).toBe(true);
    });

    it('barge_in_never_listens_during_a_read_or_a_sample', async () => {
      speech.prepare();
      speech.sample(SENTENCE_ONE.trim());
      await settle();
      await play(calls[0]);
      expect(speech.speaking()).toBe(true);
      expect(speech.answering()).toBe(false);

      speech.read('note', SENTENCE_ONE + SENTENCE_TWO, { needsSpokenReplies: false, endsWhenAnswerBegins: false });
      await settle();
      await play(calls[calls.length - 1]);
      expect(speech.speaking()).toBe(true);
      expect(speech.answering()).toBe(false);

      speech.readAutomatically('note', SENTENCE_ONE + SENTENCE_TWO);
      await settle();
      await play(calls[calls.length - 1]);
      expect(speech.speaking()).toBe(true);
      expect(speech.answering()).toBe(false);
    });

    it('skips a piece the route answered with nothing to speak and goes on', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      calls[0].answer.next(null);
      await settle();

      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim(), SENTENCE_TWO.trim()]);
      expect(context().sources).toHaveLength(0);
      expect(speech.failureKey()).toBeNull();
    });

    it('speaks the rest at the end and releases the audio when everything was played', async () => {
      speech.prepare();
      await say('Ein kurzes Wort');
      expect(calls).toHaveLength(0);

      speech.answer({ kind: 'end' });
      await settle();
      expect(calls.map((call) => call.text)).toEqual(['Ein kurzes Wort']);

      await play(calls[0]);
      expect(context().closed).toBe(false);
      context().sources[0].onended?.();
      await settle();

      expect(context().closed).toBe(true);
      expect(speech.speaking()).toBe(false);
    });

    it('releases the audio at the end when the last sentence had nothing to speak', async () => {
      speech.prepare();
      await say('Nur ein Satz');
      speech.answer({ kind: 'end' });
      await settle();
      calls[0].answer.next(null);
      await settle();

      expect(context().closed).toBe(true);
    });

    it('stops at once on cancel: no request goes on, the audio is closed, a late answer plays nothing', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      await play(calls[0]);
      const [source] = context().sources;

      speech.answer({ kind: 'cancel' });
      await settle();
      calls[0].answer.next(AUDIO());
      await settle();

      expect(source.stop).toHaveBeenCalled();
      expect(context().closed).toBe(true);
      expect(calls).toHaveLength(2);
      expect(speech.speaking()).toBe(false);
    });

    it('stops the speech of an earlier answer when the next question is prepared', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + 'x');
      await play(calls[0]);

      speech.prepare();

      expect(FakeAudioContext.instances).toHaveLength(2);
      expect(FakeAudioContext.instances[0].closed).toBe(true);
      expect(FakeAudioContext.instances[1].closed).toBe(false);
    });

    it('stops when the page language changes, and speaks again for the next question', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + 'x');
      language.set('en');
      await settle();

      expect(context().closed).toBe(true);

      speech.prepare();
      await say(SENTENCE_TWO + 'x');
      expect(calls.at(-1)).toMatchObject({ text: SENTENCE_TWO.trim(), language: 'en' });
    });

    it('stops on the stop command', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + 'x');

      speech.stop();

      expect(speech.speaking()).toBe(false);
      expect(context().closed).toBe(true);
    });
  });

  describe('read with the options of a greeting', () => {
    const FIRST = 'Guten Morgen, schön dass du da bist.';
    const SECOND = 'Drei neue Notizen warten auf dich.';
    const GREETING_TEXT = FIRST + ' ' + SECOND;

    it('speaks the greeting sentence by sentence in the page language when the voice is ready and the switch is on, and does not count as an answer for speech interruption', async () => {
      enable();

      speech.read('greeting', GREETING_TEXT, GREETING);
      await settle();

      expect(calls.map((call) => [call.text, call.language])).toEqual([[FIRST, 'de']]);
      await play(calls[0]);
      await settle();
      expect(calls.map((call) => call.text)).toEqual([FIRST, SECOND]);
      expect(speech.speaking()).toBe(true);
      expect(speech.readingKey()).toBe('greeting');
      expect(speech.answering()).toBe(false);
    });

    it('opens the audio in the call itself, so the click handler that calls it starts the sound', () => {
      enable();

      speech.read('greeting', GREETING_TEXT, GREETING);

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().resume).toHaveBeenCalled();
    });

    it('releases the audio when the last sentence was played, and no longer counts as the greeting', async () => {
      enable();
      speech.read('greeting', 'Willkommen zurück.', GREETING);
      await settle();
      await play(calls[0]);
      context().sources[0].onended?.();
      await settle();

      expect(context().closed).toBe(true);
      expect(speech.readingKey()).toBeNull();
    });

    it.each([
      ['the switch for spoken replies is off', { ...READY, spokenReplies: false }],
      ['the voice is not ready', { ...READY, ready: false, reason: 'VoiceNotInstalled' }],
    ])('does nothing when %s', async (_name, status) => {
      enable(status);

      speech.read('greeting', GREETING_TEXT, GREETING);
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(FakeAudioContext.instances).toEqual([]);
      expect(speech.readingKey()).toBeNull();
    });

    it('does nothing for a text of white space only', async () => {
      enable();

      speech.read('greeting', '   ', GREETING);
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(speech.readingKey()).toBeNull();
    });

    it('ends on the stop command and when a question is prepared', async () => {
      enable();
      speech.read('greeting', GREETING_TEXT, GREETING);
      await settle();

      speech.stop();
      expect(speech.readingKey()).toBeNull();

      speech.read('greeting', GREETING_TEXT, GREETING);
      await settle();
      speech.prepare();
      expect(speech.readingKey()).toBeNull();
      expect(calls[1].answer.observed).toBe(false);
    });
  });

  describe('read with the options of an explanation', () => {
    const FIRST = 'Die App schickt Mailtexte an den KI-Anbieter.';
    const SECOND = 'Notizen ohne KI entstehen weiter.';
    const TEXT = FIRST + ' ' + SECOND;

    it('reads the explanation sentence by sentence even with the switch for spoken replies off, and is not an answer', async () => {
      enable({ ...READY, spokenReplies: false });

      speech.read('ai-intro', TEXT, EXPLANATION);
      await settle();
      await play(calls[0]);
      await settle();

      expect(calls.map((call) => [call.text, call.language])).toEqual([
        [FIRST, 'de'],
        [SECOND, 'de'],
      ]);
      expect(speech.readingKey()).toBe('ai-intro');
      expect(speech.answering()).toBe(false);
    });

    it('opens the audio in the call itself, so the click handler that calls it starts the sound', () => {
      enable();

      speech.read('ai-intro', TEXT, EXPLANATION);

      expect(FakeAudioContext.instances).toHaveLength(1);
    });

    it('does nothing when the voice is not ready or the text is white space only', async () => {
      enable({ ...READY, ready: false, reason: 'VoiceNotInstalled' });
      speech.read('ai-intro', TEXT, EXPLANATION);
      enable();
      speech.read('ai-intro', '   ', EXPLANATION);
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(speech.readingKey()).toBeNull();
    });

    it('hands over to the next explanation and ends on the stop command', async () => {
      enable();
      speech.read('ai-intro', TEXT, EXPLANATION);
      await settle();

      speech.read('budget-hint', SECOND, EXPLANATION);
      await settle();
      expect(speech.readingKey()).toBe('budget-hint');
      expect(calls[0].answer.observed).toBe(false);

      speech.stop();
      expect(speech.readingKey()).toBeNull();
    });
  });

  describe('read with the options of a message speaker', () => {
    const FIRST = 'Du hast heute drei neue Notizen erhalten.';
    const SECOND = 'Zwei davon betreffen die Offerte.';
    const TEXT = FIRST + ' ' + SECOND;

    it('reads the text sentence by sentence in the page language, names the message being read and is not an answer', async () => {
      enable();

      speech.read('7', TEXT, MESSAGE);
      await settle();
      await play(calls[0]);
      await settle();

      expect(calls.map((call) => [call.text, call.language])).toEqual([
        [FIRST, 'de'],
        [SECOND, 'de'],
      ]);
      expect(speech.readingKey()).toBe('7');
      expect(speech.answering()).toBe(false);
    });

    it('opens the audio in the call itself, so the click handler that calls it starts the sound', () => {
      enable();

      speech.read('7', TEXT, MESSAGE);

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().resume).toHaveBeenCalled();
    });

    it.each([
      ['the switch for spoken replies is off', { ...READY, spokenReplies: false }],
      ['the voice is not ready', { ...READY, ready: false, reason: 'VoiceNotInstalled' }],
    ])('does nothing when %s', async (_name, status) => {
      enable(status);

      speech.read('7', TEXT, MESSAGE);
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(FakeAudioContext.instances).toEqual([]);
      expect(speech.readingKey()).toBeNull();
    });

    it('does nothing for a text of white space only', async () => {
      enable();

      speech.read('7', '   ', MESSAGE);
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(speech.readingKey()).toBeNull();
    });

    it('hands over to another message and stops the first one', async () => {
      enable();
      speech.read('7', TEXT, MESSAGE);
      await settle();

      speech.read('8', SECOND, MESSAGE);
      await settle();

      expect(speech.readingKey()).toBe('8');
      expect(calls[0].answer.observed).toBe(false);
    });

    it('ends on the stop command and when a question is prepared', async () => {
      enable();
      speech.read('7', TEXT, MESSAGE);
      await settle();
      speech.stop();
      expect(speech.readingKey()).toBeNull();

      speech.read('7', TEXT, MESSAGE);
      await settle();
      speech.prepare();
      expect(speech.readingKey()).toBeNull();
    });

    it('releases the audio when the last sentence was played, and no longer names the message', async () => {
      enable();
      speech.read('7', 'Nur ein kurzer Satz hier.', MESSAGE);
      await settle();
      await play(calls[0]);
      context().sources[0].onended?.();
      await settle();

      expect(speech.readingKey()).toBeNull();
      expect(context().closed).toBe(true);
    });

    it('stops when an answer begins without a prepared question, so the two never run into one another', async () => {
      enable();
      speech.read('7', TEXT, MESSAGE);
      await settle();

      speech.answer({ kind: 'begin' });
      speech.answer({ kind: 'text', text: 'Eine neue Antwort kommt jetzt. ' });
      await settle();

      expect(speech.readingKey()).toBeNull();
      expect(calls.map((call) => call.text)).toEqual([FIRST]);
    });
  });

  describe('readAutomatically (the greeting of the app)', () => {
    const FIRST = 'Guten Morgen, schön dass du da bist.';
    const SECOND = 'Drei neue Notizen warten auf dich.';

    it('speaks the greeting without a click once the audio really runs, and does not count as an answer', async () => {
      enable();

      const started = speech.readAutomatically('greeting', FIRST + ' ' + SECOND);
      await settle();

      expect(await started).toBe(true);
      expect(calls.map((call) => call.text)).toEqual([FIRST]);
      expect(speech.readingKey()).toBe('greeting');
      expect(speech.answering()).toBe(false);
      expect(context().state).toBe('running');
    });

    it('gives up at once and closes the audio when the browser keeps it suspended, and does not wait for a later gesture', async () => {
      enable();
      FakeAudioContext.staySuspended = true;

      const started = await speech.readAutomatically('greeting', FIRST);
      await settle();

      expect(started).toBe(false);
      expect(synthesize).not.toHaveBeenCalled();
      expect(context().closed).toBe(true);
      expect(speech.readingKey()).toBeNull();
    });

    it('gives up when the browser does not resume the audio in time, and speaks nothing later when it resumes after all', async () => {
      enable();
      FakeAudioContext.resumeHangs = true;

      const started = speech.readAutomatically('greeting', FIRST);
      await vi.advanceTimersByTimeAsync(SpeechOutput.AUDIO_RESUME_WAIT_MS);

      expect(await started).toBe(false);
      expect(context().closed).toBe(true);
      await vi.advanceTimersByTimeAsync(60_000);
      expect(synthesize).not.toHaveBeenCalled();
      expect(speech.readingKey()).toBeNull();
    });

    it.each([
      ['the switch for spoken replies is off', { ...READY, spokenReplies: false }],
      ['the voice is not ready', { ...READY, ready: false, reason: 'VoiceNotInstalled' }],
    ])('opens no audio when %s', async (_name, status) => {
      enable(status);

      expect(await speech.readAutomatically('greeting', FIRST)).toBe(false);

      expect(FakeAudioContext.instances).toEqual([]);
      expect(synthesize).not.toHaveBeenCalled();
    });

    it('speaks nothing when the speech was stopped while the audio was still opening', async () => {
      enable();

      const started = speech.readAutomatically('greeting', FIRST);
      speech.stop();

      expect(await started).toBe(false);
      await settle();
      expect(synthesize).not.toHaveBeenCalled();
      expect(speech.readingKey()).toBeNull();
    });

    it('leaves nothing open for a text of white space only', async () => {
      enable();

      expect(await speech.readAutomatically('greeting', '   ')).toBe(false);

      expect(context().closed).toBe(true);
    });
  });

  describe('append', () => {
    const FIRST = 'Guten Morgen, schön dass du da bist.';
    const SECOND = 'Drei neue Notizen warten auf dich.';
    const spokenTexts = (): string[] => calls.map((call) => call.text);
    const playToTheEnd = async (): Promise<void> => {
      for (let piece = 0; piece < calls.length; piece++) {
        await play(calls[piece]);
        context().sources[piece].onended?.();
        await vi.advanceTimersByTimeAsync(SpeechOutput.SENTENCE_GAP_MS);
        await settle();
      }
    };

    it('says the added words after the text that is read, in one go, and then releases the audio', async () => {
      enable();
      void speech.readAutomatically('greeting', FIRST);
      await settle();

      expect(speech.append(SECOND)).toBe(true);
      expect(spokenTexts()).toEqual([FIRST]);
      await playToTheEnd();

      expect(spokenTexts()).toEqual([FIRST, SECOND]);
      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().closed).toBe(true);
      expect(speech.speaking()).toBe(false);
    });

    it('says the added words after an answer that was handed over to its end', async () => {
      enable();
      speech.prepare();
      await say(FIRST);
      expect(speech.append('Zu früh.')).toBe(false);
      speech.answer({ kind: 'end' });

      expect(speech.append(SECOND)).toBe(true);
      await playToTheEnd();

      expect(spokenTexts()).toEqual([FIRST, SECOND]);
    });

    it('adds also while the audio is still opening, and says both in order once it runs', async () => {
      enable();
      const started = speech.readAutomatically('greeting', FIRST);
      expect(speech.speaking()).toBe(false);

      expect(speech.append(SECOND)).toBe(true);
      expect(synthesize).not.toHaveBeenCalled();
      await settle();
      expect(await started).toBe(true);
      await playToTheEnd();

      expect(spokenTexts()).toEqual([FIRST, SECOND]);
    });

    it('drops the added words with the text when the browser refuses the audio', async () => {
      enable();
      FakeAudioContext.resumeHangs = true;
      const started = speech.readAutomatically('greeting', FIRST);
      expect(speech.append(SECOND)).toBe(true);
      await vi.advanceTimersByTimeAsync(SpeechOutput.AUDIO_RESUME_WAIT_MS);

      expect(await started).toBe(false);
      expect(speech.append(SECOND)).toBe(false);
      FakeAudioContext.resumeHangs = false;
      await vi.advanceTimersByTimeAsync(60_000);
      expect(synthesize).not.toHaveBeenCalled();

      void speech.readAutomatically('greeting', FIRST);
      await settle();
      calls[0].answer.next(null);
      await settle();
      expect(spokenTexts()).toEqual([FIRST]);
    });

    const ends: [string, () => void][] = [
      ['the stop command', () => speech.stop()],
      ['the next question', () => speech.prepare()],
      ['another page language', () => language.set('fr')],
      ['muting', () => void speech.setMuted(true).subscribe()],
      ['the cancel of an answer', () => speech.answer({ kind: 'cancel' })],
    ];

    it.each(ends)('says nothing of the added words after %s, while reading', async (_name, end) => {
      enable();
      void speech.readAutomatically('greeting', FIRST);
      await settle();
      await play(calls[0]);
      speech.append(SECOND);
      expect(spokenTexts()).toEqual([FIRST, SECOND]);
      end();
      await settle();

      expect(speech.append(SECOND)).toBe(false);
      await play(calls[1]);
      await vi.advanceTimersByTimeAsync(60_000);
      expect(context().sources).toHaveLength(1);
      expect(context().closed).toBe(true);
      expect(speech.speaking()).toBe(false);
    });

    it.each(ends)('says nothing at all after %s, while the audio is still opening', async (_name, end) => {
      enable();
      await settle();
      const started = speech.readAutomatically('greeting', FIRST);
      speech.append(SECOND);
      end();
      TestBed.tick();

      expect(await started).toBe(false);
      expect(speech.append(SECOND)).toBe(false);
      await vi.advanceTimersByTimeAsync(60_000);
      expect(synthesize).not.toHaveBeenCalled();
    });

    it('adds nothing when nothing speaks, after the end and during a sample', async () => {
      enable();
      expect(speech.append(SECOND)).toBe(false);

      void speech.readAutomatically('greeting', FIRST);
      await settle();
      await playToTheEnd();
      expect(speech.append(SECOND)).toBe(false);

      speech.sample('Ciao, questa è la prova.');
      expect(speech.append(SECOND)).toBe(false);
    });
  });

  describe('whenHeard', () => {
    const FIRST = 'Guten Morgen, schön dass du da bist.';
    const SECOND = 'Drei neue Notizen warten auf dich.';
    /** What the promise said so far, 'open' while it said nothing. */
    const watch = (heard = speech.whenHeard()): { said: string } => {
      const result = { said: 'open' };
      void heard.then((value) => (result.said = value));
      return result;
    };
    const endPiece = async (piece: number): Promise<void> => {
      context().sources[piece].onended?.();
      await vi.advanceTimersByTimeAsync(SpeechOutput.SENTENCE_GAP_MS);
      await settle();
    };
    const begin = async (text = FIRST): Promise<void> => {
      enable();
      speech.read('warning', text, EXPLANATION);
      await settle();
    };

    it('says played only once the last sentence has ended', async () => {
      await begin(`${FIRST} ${SECOND}`);
      const heard = watch();
      await play(calls[0]);
      await endPiece(0);
      await play(calls[1]);
      expect(heard.said).toBe('open');

      await endPiece(1);

      expect(heard.said).toBe('played');
      expect(speech.speaking()).toBe(false);
    });

    it('covers only what was handed over before it was asked, whatever becomes of the words added later', async () => {
      await begin();
      const first = watch();
      speech.append(SECOND);
      const both = watch();
      await play(calls[0]);
      await endPiece(0);
      expect(first.said).toBe('played');
      expect(both.said).toBe('open');

      speech.stop();
      await settle();

      expect(first.said).toBe('played');
      expect(both.said).toBe('stopped');
    });

    it('gives the same result to everyone who asks for the same words', async () => {
      await begin();
      const one = watch();
      const two = watch();
      await play(calls[0]);
      await endPiece(0);

      expect([one.said, two.said]).toEqual(['played', 'played']);
    });

    it('says unheard at once when nothing was handed over', async () => {
      const never = watch();
      enable({ ...READY, ready: false, reason: 'VoiceNotInstalled' });
      speech.read('warning', FIRST, EXPLANATION);
      const refused = watch();
      enable();
      speech.prepare();
      const nothingYet = watch();
      speech.read('warning', '  ', EXPLANATION);
      const blank = watch();
      await settle();

      expect([never.said, refused.said, nothingYet.said, blank.said]).toEqual(['unheard', 'unheard', 'unheard', 'unheard']);
    });

    it('works for an answer that was handed over in one go', async () => {
      enable();
      speech.prepare();
      speech.answer({ kind: 'begin' });
      speech.answer({ kind: 'text', text: FIRST });
      speech.answer({ kind: 'end' });
      const heard = watch();
      await settle();
      await play(calls[0]);
      await endPiece(0);

      expect(heard.said).toBe('played');
    });

    it('covers the whole sentences of an answer that still streams in, so it never waits for a text without an end', async () => {
      enable();
      speech.prepare();
      await say(SENTENCE_ONE + 'Ein offener');
      const heard = watch();
      await play(calls[0]);
      await endPiece(0);

      expect(heard.said).toBe('played');
    });

    it('says stopped for the words that a new answer replaced', async () => {
      enable();
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'Rest');
      const heard = watch();
      speech.answer({ kind: 'begin' });
      await settle();

      expect(heard.said).toBe('stopped');
    });

    it.each([
      ['the voice had nothing to speak', async () => play204()],
      ['the audio cannot be decoded', async () => {
        FakeAudioContext.failDecode = true;
        await play(calls[0]);
      }],
      ['the piece cannot be started', async () => {
        context().bufferSource.start?.mockImplementation(() => {
          throw new Error('no start');
        });
        await play(calls[0]);
      }],
      ['the voice route fails', async () => {
        calls[0].answer.error(new HttpErrorResponse({ status: 503 }));
        await settle();
      }],
      ['the app handles the error of the voice route itself', async () => {
        calls[0].answer.error(new HttpErrorResponse({ ...APP_HANDLED_STATUS, error: APP_HANDLED_BODY }));
        await settle();
      }],
    ])('says unheard when %s', async (_name, fail) => {
      await begin();
      const heard = watch();
      await fail();

      expect(heard.said).toBe('unheard');
    });

    async function play204(): Promise<void> {
      calls[0].answer.next(null);
      await settle();
    }

    it('says unheard when one sentence is missing, also to one who asks afterwards, and still speaks the rest', async () => {
      await begin(`${FIRST} ${SECOND}`);
      const before = watch();
      await play204();
      const after = watch();
      await settle();
      expect([before.said, after.said]).toEqual(['unheard', 'unheard']);

      await play(calls[1]);
      expect(context().sources).toHaveLength(1);
      await endPiece(0);
      expect(speech.speaking()).toBe(false);
    });

    it('does not count a missing sentence behind the words it was asked for', async () => {
      await begin();
      const heard = watch();
      speech.append(SECOND);
      await play(calls[0]);
      calls[1].answer.next(null);
      await settle();
      expect(heard.said).toBe('open');
      await endPiece(0);

      expect(heard.said).toBe('played');
    });

    it.each<[string, () => void]>([
      ['the stop command', () => speech.stop()],
      ['the next question', () => speech.prepare()],
      ['another text', () => speech.read('other', SECOND, EXPLANATION)],
      ['another page language', () => language.set('fr')],
      ['muting', () => void speech.setMuted(true).subscribe()],
      ['the folded bar', () => folded.forEach((listener) => listener({ type: 'folded' }))],
      ['the end of the conversation mode, which closes the audio itself', () => TestBed.inject(SpeechPlaybackQueueService).keepOpen(false)],
    ])('says stopped after %s', async (_name, end) => {
      await begin();
      const heard = watch();
      await play(calls[0]);
      end();
      await settle();

      expect(heard.said).toBe('stopped');
    });

    it('does not stay open when the audio is closed past it while the voice route still works', async () => {
      await begin();
      const heard = watch();
      TestBed.inject(SpeechPlaybackQueueService).keepOpen(false);
      await play(calls[0]);

      expect(heard.said).toBe('unheard');
      expect(speech.speaking()).toBe(false);
    });

    it('starts afresh with the next text: what the one before lost does not count', async () => {
      await begin(`${FIRST} ${SECOND}`);
      await play204();
      await play(calls[1]);
      speech.read('other', SECOND, EXPLANATION);
      const heard = watch();
      await settle();
      await play(calls[2]);
      FakeAudioContext.instances[1].sources[0].onended?.();
      await settle();

      expect(heard.said).toBe('played');
    });

    describe('while readAutomatically still opens the audio', () => {
      it('covers the text and says played at its end', async () => {
        enable();
        void speech.readAutomatically('warning', FIRST);
        const heard = watch();
        speech.append(SECOND);
        await settle();
        expect(heard.said).toBe('open');
        await play(calls[0]);
        await endPiece(0);

        expect(heard.said).toBe('played');
      });

      it('says unheard when the browser keeps the audio closed', async () => {
        enable();
        FakeAudioContext.staySuspended = true;
        void speech.readAutomatically('warning', FIRST);
        const heard = watch();
        await settle();

        expect(heard.said).toBe('unheard');
      });

      it('says stopped when it is stopped meanwhile', async () => {
        enable();
        void speech.readAutomatically('warning', FIRST);
        const heard = watch();
        speech.stop();
        await settle();

        expect(heard.said).toBe('stopped');
      });
    });

    describe('when the audio does not run although the piece was started', () => {
      beforeEach(() => (FakeAudioContext.staySuspended = true));

      it('gives up after the limit: unheard, silent, and nothing starts later', async () => {
        await begin(`${FIRST} ${SECOND}`);
        const heard = watch();
        await play(calls[0]);
        await play(calls[1]);
        await vi.advanceTimersByTimeAsync(SpeechOutput.AUDIO_START_LIMIT_MS - 1);
        expect(heard.said).toBe('open');
        expect(speech.speaking()).toBe(true);
        await vi.advanceTimersByTimeAsync(1);
        await settle();

        expect(heard.said).toBe('unheard');
        expect(speech.speaking()).toBe(false);
        expect(speech.failureKey()).toBeNull();
        expect(context().closed).toBe(true);
        expect(calls).toHaveLength(2);
      });

      it('goes on when the audio runs before the limit, as with wireless headphones', async () => {
        await begin();
        const heard = watch();
        await play(calls[0]);
        await vi.advanceTimersByTimeAsync(SpeechOutput.AUDIO_START_LIMIT_MS - 1);
        context().turn('running');
        await vi.advanceTimersByTimeAsync(60_000);
        expect(heard.said).toBe('open');
        expect(speech.speaking()).toBe(true);
        await endPiece(0);

        expect(heard.said).toBe('played');
      });

      it('stays open while the system interrupts a sentence that was already heard', async () => {
        await begin();
        const heard = watch();
        await play(calls[0]);
        context().turn('running');
        context().turn('suspended');
        await vi.advanceTimersByTimeAsync(60_000);
        expect(heard.said).toBe('open');
        context().turn('running');
        await endPiece(0);

        expect(heard.said).toBe('played');
      });

      it('gives up in the conversation mode too, keeps its audio open and lets the next answer speak', async () => {
        const queue = TestBed.inject(SpeechPlaybackQueueService);
        queue.keepOpen(true);
        await begin();
        const heard = watch();
        await play(calls[0]);
        await vi.advanceTimersByTimeAsync(SpeechOutput.AUDIO_START_LIMIT_MS);
        await settle();
        expect(heard.said).toBe('unheard');
        expect(speech.speaking()).toBe(false);
        expect(context().closed).toBe(false);

        FakeAudioContext.staySuspended = false;
        speech.read('warning', SECOND, EXPLANATION);
        const next = watch();
        await settle();
        await play(calls[1]);
        await vi.advanceTimersByTimeAsync(SpeechOutput.AUDIO_START_LIMIT_MS);
        await endPiece(1);
        expect(next.said).toBe('played');
        queue.keepOpen(false);
      });
    });
  });

  describe('sample', () => {
    it('speaks one fixed sentence in the page language when the voice is ready, even with the switch off, and releases the audio', async () => {
      enable({ ...READY, spokenReplies: false });
      language.set('it');

      speech.sample('Ciao, questa è la prova.');
      await settle();

      expect(calls.map((call) => [call.text, call.language])).toEqual([['Ciao, questa è la prova.', 'it']]);
      await play(calls[0]);
      expect(speech.speaking()).toBe(true);
      expect(speech.answering()).toBe(false);
      context().sources[0].onended?.();
      await settle();
      expect(context().closed).toBe(true);
      expect(speech.speaking()).toBe(false);
    });

    it('does nothing when the voice is not ready', async () => {
      enable({ ...READY, ready: false, reason: 'VoiceNotInstalled' });

      speech.sample('Hallo');
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(FakeAudioContext.instances).toEqual([]);
    });

    it('shows the translated failure when the sample fails', async () => {
      enable();
      speech.sample('Hallo');
      await settle();
      const body = Uint8Array.from([...'{"kind":"VoiceNotInstalled"}'].map((character) => character.charCodeAt(0))).buffer;
      calls[0].answer.error(new HttpErrorResponse({ status: 409, error: body }));
      await settle();

      expect(speech.failureKey()).toBe('speech.voice-error.voice-not-installed');
    });
  });

  it('tells while the state of the voice is being asked', () => {
    speech.refresh();
    expect(speech.refreshing()).toBe(true);

    statusAnswer.next(READY);
    expect(speech.refreshing()).toBe(false);

    speech.refresh();
    statusAnswer.error(new Error('x'));
    expect(speech.refreshing()).toBe(false);
    expect(speech.status()).toBeNull();
  });

  describe('when a synthesis fails', () => {
    beforeEach(() => enable());

    const failWith = async (status: number, kind: string | null): Promise<void> => {
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      const body = kind === null ? null : Uint8Array.from([...`{"kind":"${kind}"}`].map((character) => character.charCodeAt(0))).buffer;
      calls[0].answer.error(new HttpErrorResponse({ status, error: body }));
      await settle();
    };

    it.each([
      [429, 'Busy', 'speech.voice-error.busy'],
      [409, 'VoiceNotInstalled', 'speech.voice-error.voice-not-installed'],
      [409, 'NotConfigured', 'speech.voice-error.not-configured'],
      [502, 'Unreachable', 'speech.voice-error.unreachable'],
      [0, null, 'errors.unreachable'],
    ])('stops, asks for no more, and shows the translated text of %s %s', async (status, kind, key) => {
      await failWith(status, kind);

      expect(speech.failureKey()).toBe(key);
      expect(calls).toHaveLength(1);
      expect(context().closed).toBe(true);
      expect(speech.speaking()).toBe(false);
    });

    it('stops, does not repeat the request and shows nothing for an error the app handles itself', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      calls[0].answer.error(new HttpErrorResponse({ ...APP_HANDLED_STATUS, error: APP_HANDLED_BODY }));
      await settle();

      expect(speech.failureKey()).toBeNull();
      expect(calls).toHaveLength(1);
      expect(speech.speaking()).toBe(false);
    });

    it('does not repeat the request and shows nothing for a 401 (the sign-in page takes over)', async () => {
      await failWith(401, null);

      expect(speech.failureKey()).toBeNull();
      expect(calls).toHaveLength(1);
    });

    it('clears the failure when the next question is prepared', async () => {
      await failWith(429, 'Busy');
      speech.prepare();

      expect(speech.failureKey()).toBeNull();
    });
  });
  describe('when the shell folds the bar', () => {
    it('stops reading aloud', async () => {
      enable();
      speech.prepare();
      await say(SENTENCE_ONE);
      expect(speech.speaking()).toBe(true);

      folded.forEach((listener) => listener({ type: 'folded' }));

      expect(speech.speaking()).toBe(false);
    });
  });

  describe('when the window is hidden or folded away', () => {
    let visibility: DocumentVisibilityState;

    const show = (state: DocumentVisibilityState): void => {
      visibility = state;
      document.dispatchEvent(new Event('visibilitychange'));
    };

    beforeEach(() => {
      visibility = 'visible';
      vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
      hosted = true;
      enable();
    });

    afterEach(() => vi.restoreAllMocks());

    it('stops a running answer and keeps the rest of it silent after it is visible again, and speaks the next one', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + 'Und');
      await play(calls[0]);

      show('hidden');
      expect(speech.speaking()).toBe(false);
      expect(context().state).toBe('closed');

      show('visible');
      speech.answer({ kind: 'text', text: ' noch mehr. ' + SENTENCE_TWO });
      speech.answer({ kind: 'end' });
      await settle();
      expect(calls).toHaveLength(1);
      expect(speech.speaking()).toBe(false);

      speech.prepare();
      await say(SENTENCE_TWO + 'Und');
      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim(), SENTENCE_TWO.trim()]);
    });

    it('does not start an answer that begins while hidden, also when it gets visible during the answer', async () => {
      speech.prepare();
      show('hidden');

      await say(SENTENCE_ONE + 'Und');
      show('visible');
      speech.answer({ kind: 'text', text: ' dann. ' + SENTENCE_TWO });
      speech.answer({ kind: 'end' });
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
    });

    it('opens no audio for a question prepared while hidden', async () => {
      show('hidden');

      speech.prepare();
      await say(SENTENCE_ONE + 'Und');

      expect(FakeAudioContext.instances).toEqual([]);
      expect(synthesize).not.toHaveBeenCalled();
    });

    it('stops a text that is read and does not resume it', async () => {
      speech.read('note', SENTENCE_ONE + SENTENCE_TWO, EXPLANATION);
      await settle();

      show('hidden');
      show('visible');
      await settle();

      expect(speech.readingKey()).toBeNull();
      expect(calls).toHaveLength(1);
    });

    it('starts no sample, no read and no automatic read while hidden', async () => {
      show('hidden');

      speech.sample(SENTENCE_ONE);
      speech.read('note', SENTENCE_ONE, EXPLANATION);
      const automatic = await speech.readAutomatically('greeting', SENTENCE_ONE);

      expect(automatic).toBe(false);
      expect(FakeAudioContext.instances).toEqual([]);
      expect(synthesize).not.toHaveBeenCalled();
    });

    it('reads on an explicit action again once visible', async () => {
      show('hidden');
      show('visible');

      speech.read('note', SENTENCE_ONE, EXPLANATION);
      await settle();

      expect(speech.readingKey()).toBe('note');
    });
  });

  describe('when the page of a browser or a phone is hidden', () => {
    let visibility: DocumentVisibilityState;

    const show = (state: DocumentVisibilityState): void => {
      visibility = state;
      document.dispatchEvent(new Event('visibilitychange'));
    };

    beforeEach(() => {
      visibility = 'visible';
      vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
      enable();
    });

    afterEach(() => vi.restoreAllMocks());

    it('keeps speaking a running answer to its end', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + 'Und');

      show('hidden');
      await play(calls[0]);
      expect(speech.speaking()).toBe(true);
      expect(context().state).not.toBe('closed');

      speech.answer({ kind: 'text', text: ' noch mehr. ' + SENTENCE_TWO });
      speech.answer({ kind: 'end' });
      await settle();
      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim(), 'Und noch mehr. ' + SENTENCE_TWO.trim()]);
    });

    it('speaks a question prepared while hidden', async () => {
      show('hidden');

      speech.prepare();
      await say(SENTENCE_ONE + 'Und');

      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim()]);
    });

    it('starts a sample while hidden', async () => {
      show('hidden');

      speech.sample(SENTENCE_ONE);
      await settle();

      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim()]);
    });

    it('reads a text while hidden', async () => {
      show('hidden');

      speech.read('note', SENTENCE_ONE, EXPLANATION);
      await settle();

      expect(speech.readingKey()).toBe('note');
    });

    it('reads a briefing automatically while hidden', async () => {
      show('hidden');

      const started = speech.readAutomatically('greeting', SENTENCE_ONE);
      await settle();

      expect(await started).toBe(true);
      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim()]);
    });

    it('keeps reading a running briefing when the screen locks', async () => {
      const started = speech.readAutomatically('greeting', SENTENCE_ONE + SENTENCE_TWO);
      await settle();
      expect(await started).toBe(true);

      show('hidden');
      await play(calls[0]);

      expect(speech.readingKey()).toBe('greeting');
      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim(), SENTENCE_TWO.trim()]);
    });
  });

  describe('the generic API of the library', () => {
    it('a_sample_in_the_card_stops_a_running_answer', async () => {
      enable();
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      expect(speech.answering()).toBe(true);

      speech.sample('Hallo, so klingt die Stimme.');
      await settle();

      expect(speech.answering()).toBe(false);
      expect(speech.speaking()).toBe(true);
      expect(calls[0].answer.observed).toBe(false);
      expect(calls.at(-1)?.text).toBe('Hallo, so klingt die Stimme.');
    });

    it('toggleRead_starts_then_stops_the_same_key_and_switches_to_another_key', async () => {
      enable();

      speech.toggleRead('7', SENTENCE_ONE, MESSAGE);
      await settle();
      expect(speech.readingKey()).toBe('7');

      speech.toggleRead('8', SENTENCE_TWO, MESSAGE);
      await settle();
      expect(speech.readingKey()).toBe('8');
      expect(calls[0].answer.observed).toBe(false);

      speech.toggleRead('8', SENTENCE_TWO, MESSAGE);
      expect(speech.readingKey()).toBeNull();
      expect(speech.speaking()).toBe(false);
      expect(calls).toHaveLength(2);
    });

    it('setMuted_sets_only_the_switch_of_this_device_and_refreshes_the_status', async () => {
      enable();
      speech.prepare();
      await say(SENTENCE_ONE + 'x');
      const revision = TestBed.inject(SpeechSettingsRevisionService).revision();
      let result: unknown = null;

      speech.setMuted(true).subscribe((value) => (result = value));
      expect(speech.speaking()).toBe(false);
      expect(setSpokenReplies).toHaveBeenCalledWith(false);
      expect(updateSettings).not.toHaveBeenCalled();
      updateAnswer.next();
      updateAnswer.complete();

      expect(result).toEqual({ errorKey: null, sessionEnded: false });
      expect(speech.refreshing()).toBe(true);
      statusAnswer.next({ ...READY, spokenReplies: false });
      expect(speech.muted()).toBe(true);
      expect(speech.enabled()).toBe(false);
      expect(TestBed.inject(SpeechSettingsRevisionService).revision()).toBe(revision + 1);

      speech.setMuted(false).subscribe();
      expect(setSpokenReplies).toHaveBeenLastCalledWith(true);
    });

    it('setMuted_maps_a_refusal_to_its_key_and_401_to_session_ended', () => {
      enable();
      const revision = TestBed.inject(SpeechSettingsRevisionService).revision();
      const results: unknown[] = [];
      setSpokenReplies.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 413 })));
      speech.setMuted(true).subscribe((value) => results.push(value));

      setSpokenReplies.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 401 })));
      speech.setMuted(true).subscribe((value) => results.push(value));

      expect(results).toEqual([
        { errorKey: 'speech.save-error.too-large', sessionEnded: false },
        { errorKey: null, sessionEnded: true },
      ]);
      expect(TestBed.inject(SpeechSettingsRevisionService).revision()).toBe(revision);
    });

    it('setMuted gives no text for an error the app handles itself and marks it as handled', () => {
      enable();
      const results: unknown[] = [];
      setSpokenReplies.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ ...APP_HANDLED_STATUS, error: APP_HANDLED_BODY })));
      speech.setMuted(true).subscribe((value) => results.push(value));

      expect(results).toEqual([{ errorKey: null, sessionEnded: false, handledByApp: true }]);
    });

    it('muted is false while the state is not known and follows the switch for spoken replies', () => {
      expect(speech.muted()).toBe(false);
      enable({ ...READY, spokenReplies: false });
      expect(speech.muted()).toBe(true);
      enable();
      expect(speech.muted()).toBe(false);
    });

    it('a_busy_voice_stops_and_shows_the_busy_text_without_retry', async () => {
      enable();
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      const body = Uint8Array.from([...'{"kind":"Busy"}'].map((character) => character.charCodeAt(0))).buffer;
      calls[0].answer.error(new HttpErrorResponse({ status: 429, error: body }));
      await settle();
      await vi.advanceTimersByTimeAsync(60_000);

      expect(speech.failureKey()).toBe('speech.voice-error.busy');
      expect(synthesize).toHaveBeenCalledTimes(1);
      expect(speech.speaking()).toBe(false);
    });

    it('a_late_synthesis_answer_after_stop_is_not_played', async () => {
      enable();
      speech.prepare();
      await say(SENTENCE_ONE + 'x');
      const [call] = calls;

      speech.stop();
      call.answer.next(AUDIO());
      await settle();

      expect(context().sources).toHaveLength(0);
      expect(context().decodeAudioData).not.toHaveBeenCalled();
      expect(speech.speaking()).toBe(false);
    });

    it('with_app_prefixes_a_token_split_across_two_text_events_is_spoken_in_one_piece', async () => {
      speech.stop();
      TestBed.resetTestingModule();
      configure(['NAME']);
      enable();
      speech.prepare();
      const events: SpeechAnswerEvent[] = [
        { kind: 'begin' },
        { kind: 'text', text: 'Bitte ruf heute noch NAME.' },
        { kind: 'text', text: ' 0001 morgen an, danke dir sehr. Und' },
      ];
      for (const event of events) speech.answer(event);
      await settle();

      expect(calls.map((call) => call.text)).toEqual(['Bitte ruf heute noch NAME. 0001 morgen an, danke dir sehr.']);
    });

    it('without app prefixes the same two text events are cut after the token prefix', async () => {
      enable();
      speech.prepare();
      await say('Bitte ruf heute noch NAME.', ' 0001 morgen an, danke dir sehr. Und');

      expect(calls.map((call) => call.text)).toEqual(['Bitte ruf heute noch NAME.']);
    });
  });
});
