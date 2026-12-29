// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The conversation mode: a talk back and forth with the app, only while it is switched on. The app provides it next to
 * SpeechInputController together with KC_CONVERSATION_HOST, and forwards the events of its answers to
 * SpeechOutputController.answer as always. start must be called synchronously in the click that switches the mode on (it opens
 * the audio, which then stays open until the mode ends). The microphone hears speech; after a pause the part goes to the
 * recognition (without AI correction) while the microphone listens on, and parts said before the turn is sent are joined. The
 * turn is sent at once when it ends a sentence, else after a longer quiet. While the app thinks or speaks, and while a card waits
 * for a click, the microphone is closed. stop (the button, Esc) ends voice and run at once. The mode ends by itself after two
 * minutes without recognised words, after 30 minutes, and when the app is no longer in front, the bar is folded, the page is
 * hidden or left, the person signs out, the language changes, or the microphone is taken or lost. Whatever was recorded and not
 * yet sent is then dropped, never sent. Nothing about the mode is stored.
 * @param state - off, listening, understanding, thinking, speaking or awaiting-click
 * @param level - Lit bars of the level meter
 * @param messageKey - i18n key of why the mode ended or a turn was dropped; null when there is nothing to say
 * @param messageParams - The values the text of messageKey names
 */
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';
import { KcBarOrigin } from '../../bar/provenance/kc-bar-origin.constants';
import { injectErrorHandledByApp, KcShellBridgeService, KcShellMessageType, PreferenceStorageService, statusOf, UiLanguage } from '../../core';
import { KcFrontService } from '../../frame/outside/kc-front.service';
import { LanguageService } from '../../language';
import { SpeechInputController } from '../input/speech-input.controller';
import { AudioCaptureService } from '../media/audio-capture.service';
import { SpeechPlaybackQueueService } from '../media/speech-playback-queue.service';
import { SpeechOutputController } from '../output/speech-output.controller';
import { toAudioDeviceId } from '../shared/audio-device-id.helper';
import { AudioRecording } from '../shared/audio-recording.interface';
import { CaptureStart } from '../shared/capture-start.type';
import { DataSpeechService } from '../shared/data-speech.service';
import { mutedMicrophoneMessage } from '../shared/microphone-message.helper';
import { MICROPHONE_RECORD_FAILURE_KEYS, MicrophoneRecordKeys } from '../shared/microphone-test-keys.constants';
import { nextRecordingVoice, RECORDING_VOICE_START } from '../shared/recording-voice.helper';
import { RecordingVoiceState } from '../shared/recording-voice-state.interface';
import { SpeechStorageKeys } from '../shared/speech-storage-keys.constants';
import { speechTranscribeErrorKey } from '../shared/speech-transcribe-error-key.helper';
import { MILLISECONDS_PER_SECOND, SpeechLimits, WAV_MEDIA_TYPE } from '../shared/speech.constants';
import { VOICE_ACTIVITY_START } from '../shared/voice-activity.helper';
import { encodeWav } from '../shared/wav-encoder.helper';
import { CONVERSATION_END_KEY, Conversation, ConversationKeys, ConversationStates } from './conversation.constants';
import { KC_CONVERSATION_HOST } from './conversation-host.token';
import { ConversationState } from './conversation-state.type';
import { endsSentence, isFillerOnly } from './conversation-text.helper';
import { SpeechConversationFlagService } from './speech-conversation-flag.service';

const VISIBILITY_EVENT = 'visibilitychange';
const PAGE_LEFT_EVENT = 'pagehide';
const KEY_EVENT = 'keydown';
const HIDDEN_STATE: DocumentVisibilityState = 'hidden';
const PADDING_SECONDS = Conversation.SILENCE_PADDING_MS / MILLISECONDS_PER_SECOND;
const PRE_ROLL_SECONDS = PADDING_SECONDS + SpeechLimits.CAPTURE_BUFFER_SAMPLES / SpeechLimits.TARGET_SAMPLE_RATE;
const PART_SECONDS = Conversation.MAX_PART_SECONDS + Conversation.PART_MARGIN_SECONDS;
const NO_PARAMS: Readonly<Record<string, string>> = {};

@Injectable()
export class KcConversationController {
  private readonly host = inject(KC_CONVERSATION_HOST);
  private readonly input = inject(SpeechInputController);
  private readonly output = inject(SpeechOutputController);
  private readonly playback = inject(SpeechPlaybackQueueService);
  private readonly capture = inject(AudioCaptureService);
  private readonly api = inject(DataSpeechService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly language = inject(LanguageService).language;
  private readonly front = inject(KcFrontService).front;
  private readonly flag = inject(SpeechConversationFlagService);
  private readonly document = inject(DOCUMENT);
  private readonly handledByApp = injectErrorHandledByApp();

  private readonly stateValue = signal<ConversationState>(ConversationStates.OFF);
  private readonly levelValue = signal(0);
  private readonly message = signal<string | null>(null);
  private readonly params = signal<Readonly<Record<string, string>>>(NO_PARAMS);
  private readonly answerRunning = signal(false);
  private readonly ender = (): void => this.end(null);

  private run = 0;
  private hearing = false;
  private session: number | null = null;
  private voice: RecordingVoiceState = RECORDING_VOICE_START;
  private inSpeech = false;
  private partMs = 0;
  private quietMs = 0;
  private parts: string[] = [];
  private waiting: AudioRecording[] = [];
  private request: Subscription | null = null;
  private turnLanguage: UiLanguage = this.language();
  private reopenTimer: ReturnType<typeof setTimeout> | null = null;
  private idleTimer: ReturnType<typeof setTimeout> | null = null;
  private limitTimer: ReturnType<typeof setTimeout> | null = null;

  readonly state = this.stateValue.asReadonly();
  readonly active = computed(() => this.stateValue() !== ConversationStates.OFF);
  readonly available = computed(() => this.input.available());
  readonly level = this.levelValue.asReadonly();
  readonly messageKey = this.message.asReadonly();
  readonly messageParams = this.params.asReadonly();

  constructor() {
    const destroyRef = inject(DestroyRef);
    destroyRef.onDestroy(this.ender);
    const onVisibilityChange = (): void => {
      if (this.document.visibilityState === HIDDEN_STATE) this.end(null);
    };
    const onKey = (event: Event): void => {
      if ((event as KeyboardEvent).key === CONVERSATION_END_KEY) this.stop();
    };
    const view = this.document.defaultView;
    this.document.addEventListener(VISIBILITY_EVENT, onVisibilityChange);
    this.document.addEventListener(KEY_EVENT, onKey, true);
    view?.addEventListener(PAGE_LEFT_EVENT, this.ender);
    destroyRef.onDestroy(() => {
      this.document.removeEventListener(VISIBILITY_EVENT, onVisibilityChange);
      this.document.removeEventListener(KEY_EVENT, onKey, true);
      view?.removeEventListener(PAGE_LEFT_EVENT, this.ender);
    });
    destroyRef.onDestroy(
      inject(KcShellBridgeService).onMessage((message) => {
        if (message.type === KcShellMessageType.FOLDED || message.type === KcShellMessageType.SIGNED_OUT) this.end(null);
      }),
    );
    const answers = this.output.answerEvents.subscribe((event) => {
      if (!this.active()) return;
      this.answerRunning.set(event.kind === 'begin' || event.kind === 'text');
    });
    destroyRef.onDestroy(() => answers.unsubscribe());
    effect(() => {
      if (!this.front()) untracked(() => this.end(null));
    });
    effect(() => {
      const language = this.language();
      untracked(() => {
        if (language !== this.turnLanguage) this.end(null);
        this.turnLanguage = language;
      });
    });
    effect(() => {
      const session = this.capture.session();
      untracked(() => {
        if (this.session !== null && session !== this.session) this.end(null);
      });
    });
    effect(() => {
      const muted = this.capture.muted();
      untracked(() => {
        if (muted && this.session !== null) this.end(mutedMicrophoneMessage().key);
      });
    });
    effect(() => {
      this.host.cardOpen();
      this.output.speaking();
      this.answerRunning();
      untracked(() => this.follow());
    });
  }

  start(): boolean {
    if (this.active() || !this.available() || !this.front() || this.document.visibilityState === HIDDEN_STATE) return false;
    this.input.cancel();
    this.output.stop();
    this.playback.keepOpen(true);
    this.playback.prime();
    this.flag.begin(this.ender);
    this.say(null);
    this.turnLanguage = this.language();
    this.answerRunning.set(false);
    this.stateValue.set(ConversationStates.LISTENING);
    this.limitTimer = setTimeout(() => this.end(ConversationKeys.ENDED_LIMIT), Conversation.MAX_DURATION_MS);
    this.follow();
    if (this.blocked() === null) void this.open();
    return true;
  }

  stop(): void {
    if (!this.active()) return;
    const running = this.answerRunning();
    this.end(null);
    if (running) this.host.stopRun();
  }

  private end(messageKey: string | null): void {
    if (!this.active()) return;
    this.stateValue.set(ConversationStates.OFF);
    this.answerRunning.set(false);
    this.closeMicrophone();
    this.clear(this.idleTimer);
    this.clear(this.limitTimer);
    this.clear(this.reopenTimer);
    this.idleTimer = this.limitTimer = this.reopenTimer = null;
    this.flag.clear(this.ender);
    this.playback.keepOpen(false);
    this.output.stop();
    this.say(messageKey);
  }

  private blocked(): ConversationState | null {
    if (this.host.cardOpen()) return ConversationStates.AWAITING_CLICK;
    if (this.output.speaking()) return ConversationStates.SPEAKING;
    return this.answerRunning() ? ConversationStates.THINKING : null;
  }

  private follow(): void {
    if (!this.active()) return;
    const blocked = this.blocked();
    if (blocked !== null) {
      this.closeMicrophone();
      this.clear(this.reopenTimer);
      this.clear(this.idleTimer);
      this.reopenTimer = this.idleTimer = null;
      this.stateValue.set(blocked);
      return;
    }
    if (this.hearing || this.reopenTimer !== null) return;
    this.reopenTimer = setTimeout(() => {
      this.reopenTimer = null;
      void this.open();
    }, Conversation.REOPEN_DELAY_MS);
  }

  private async open(): Promise<void> {
    if (!this.active() || this.hearing || this.blocked() !== null) return;
    this.hearing = true;
    this.clear(this.reopenTimer);
    this.reopenTimer = null;
    this.voice = RECORDING_VOICE_START;
    this.resetPart();
    this.quietMs = 0;
    this.stateValue.set(ConversationStates.LISTENING);
    this.waitForWords();
    const run = ++this.run;
    const stored = toAudioDeviceId(this.storage.read(SpeechStorageKeys.AUDIO_INPUT_DEVICE));
    let started = await this.record(stored, run);
    if (stored !== null && started === 'no-device' && run === this.run) started = await this.record(null, run);
    if (run !== this.run) return;
    if (started !== 'started') {
      if (started !== 'cancelled') this.end(MICROPHONE_RECORD_FAILURE_KEYS[started]);
      else this.end(null);
      return;
    }
    this.session = this.capture.session();
    this.capture.roll(PRE_ROLL_SECONDS);
  }

  private record(deviceId: string | null, run: number): Promise<CaptureStart> {
    return this.capture.start(
      deviceId,
      (bars) => {
        if (run === this.run) this.levelValue.set(bars);
      },
      () => {
        if (run === this.run) this.end(MicrophoneRecordKeys.LOST);
      },
      PART_SECONDS,
      (rms, blockMs) => {
        if (run === this.run && this.session !== null) this.onBlock(rms, blockMs);
      },
    );
  }

  private closeMicrophone(): void {
    this.run++;
    this.request?.unsubscribe();
    this.request = null;
    this.waiting = [];
    this.parts = [];
    this.resetPart();
    this.levelValue.set(0);
    if (!this.hearing) return;
    this.hearing = false;
    const session = this.session;
    this.session = null;
    if (session === null || this.capture.session() === session) this.capture.release();
  }

  private resetPart(): void {
    this.voice = { ...this.voice, activity: VOICE_ACTIVITY_START, softMs: 0 };
    this.inSpeech = false;
    this.partMs = 0;
  }

  private onBlock(rms: number, blockMs: number): void {
    this.voice = nextRecordingVoice(this.voice, rms, blockMs);
    const activity = this.voice.activity;
    if (!this.inSpeech) {
      this.quietMs += blockMs;
      if (activity.heard && activity.silentMs === 0) this.beginPart(blockMs);
    } else {
      this.partMs += blockMs;
      this.quietMs = activity.silentMs;
      if (activity.silentMs >= Conversation.UTTERANCE_PAUSE_MS) {
        this.cutPart((activity.silentMs - Conversation.SILENCE_PADDING_MS) / MILLISECONDS_PER_SECOND);
        this.resetPart();
        this.capture.roll(PRE_ROLL_SECONDS);
      } else if (this.partMs >= Conversation.MAX_PART_SECONDS * MILLISECONDS_PER_SECOND) {
        this.cutPart(0);
        this.partMs = 0;
      }
    }
    this.settle();
  }

  private beginPart(blockMs: number): void {
    this.inSpeech = true;
    this.partMs = blockMs;
    this.quietMs = 0;
    this.say(null);
    this.capture.keepAll(PART_SECONDS);
  }

  private cutPart(dropTailSeconds: number): void {
    const recording = this.capture.take(dropTailSeconds);
    if (recording === null) return;
    this.waiting.push(recording);
    this.recognise();
  }

  private recognise(): void {
    if (this.request !== null) return;
    const recording = this.waiting.shift();
    if (recording === undefined) return;
    const wav = encodeWav(recording.samples, recording.sampleRate);
    let done = false;
    const request = this.api.transcribe(new Blob([wav], { type: WAV_MEDIA_TYPE }), this.turnLanguage).subscribe({
      next: (answer) => {
        done = true;
        this.request = null;
        const text = answer.text.trim();
        if (text !== '') this.parts.push(text);
        if (!isFillerOnly(text)) this.waitForWords();
        this.recognise();
        this.settle();
      },
      error: (failure: unknown) => {
        done = true;
        this.request = null;
        const body = failure instanceof HttpErrorResponse ? failure.error : null;
        if (this.handledByApp(failure)) this.end(null);
        else this.end(speechTranscribeErrorKey(statusOf(failure), body));
      },
    });
    if (!done) this.request = request;
  }

  private settle(): void {
    if (!this.hearing || this.blocked() !== null) return;
    const recognising = this.request !== null || this.waiting.length > 0;
    this.stateValue.set(recognising && !this.inSpeech ? ConversationStates.UNDERSTANDING : ConversationStates.LISTENING);
    if (recognising || this.inSpeech || this.parts.length === 0) return;
    const text = this.parts.join(' ');
    if (!endsSentence(text) && this.quietMs < Conversation.OPEN_END_PAUSE_MS) return;
    this.parts = [];
    if (!isFillerOnly(text)) this.send(text);
  }

  private send(text: string): void {
    this.closeMicrophone();
    this.output.prepare();
    this.answerRunning.set(true);
    this.stateValue.set(ConversationStates.THINKING);
    this.clear(this.idleTimer);
    this.idleTimer = null;
    if (this.host.send({ text, origin: KcBarOrigin.HEARD, language: this.turnLanguage })) return;
    this.answerRunning.set(false);
    this.say(ConversationKeys.SEND_REFUSED);
    this.follow();
  }

  private waitForWords(): void {
    this.clear(this.idleTimer);
    this.idleTimer = setTimeout(() => this.end(ConversationKeys.ENDED_IDLE), Conversation.IDLE_END_MS);
  }

  private clear(timer: ReturnType<typeof setTimeout> | null): void {
    if (timer !== null) clearTimeout(timer);
  }

  private say(messageKey: string | null, params: Readonly<Record<string, string>> = NO_PARAMS): void {
    this.message.set(messageKey);
    this.params.set(params);
  }
}
