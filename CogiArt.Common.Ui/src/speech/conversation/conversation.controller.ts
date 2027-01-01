// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The conversation mode: a talk back and forth with the app, only while it is switched on. The app provides it next to
 * SpeechInputController together with KC_CONVERSATION_HOST, and forwards the events of its answers to
 * SpeechOutputController.answer as always. start must be called synchronously in the click that switches the mode on (it opens
 * the audio, which then stays open until the mode ends). The microphone hears speech; after a pause the part goes to the
 * recognition (without AI correction) while the microphone listens on, and parts said before the turn is sent are joined. The
 * turn is sent at once when it ends a sentence, else after a longer quiet. While the app works or speaks, while a card waits
 * for a click and while the page locks the microphone, the microphone is closed.
 * The mode only runs with the app's own speech service: start refuses a cloud model or a status that does not say so, asks for
 * the status again, and a status that says otherwise later, or that cannot be read, ends the mode. Every recording also tells the
 * server to refuse a cloud model. start also refuses while a dictation is not finished.
 * stopAnswer (the stop button; Esc does it by itself) ends voice and answer at once and drops what was not sent yet; the mode
 * listens on. end is the mode's own switch: it ends voice, answer and mode. The mode ends by itself, always with a messageKey,
 * after two minutes without recognised words, after 30 minutes, when one turn is longer than two minutes, and when the app is
 * no longer in front, the bar is folded or no longer on the screen, the page is hidden or left, the person signs out, the language changes, the
 * recognition or the sending fails, or the microphone is taken, muted or lost. Whatever was recorded and not yet sent is then dropped, never
 * sent. Nothing about the mode is stored.
 * @param state - off, listening, understanding, thinking, speaking or awaiting-click
 * @param level - Lit bars of the level meter
 * @param messageKey - i18n key of why the mode did not start or ended, or why a turn was dropped; null when there is nothing to say
 */
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, effect, ErrorHandler, inject, Injectable, RendererFactory2, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';
import { isCompositionKey } from '../../bar/kc-bar-composition-key.helper';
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
import { SpeechErrorKeys } from '../shared/speech-error-keys.constants';
import { speechFailureKindOf } from '../shared/speech-failure-kind.helper';
import { SpeechStorageKeys } from '../shared/speech-storage-keys.constants';
import { speechTranscribeErrorKey } from '../shared/speech-transcribe-error-key.helper';
import { MILLISECONDS_PER_SECOND, SpeechFailureKind, SpeechLimits, WAV_MEDIA_TYPE } from '../shared/speech.constants';
import { VOICE_ACTIVITY_START } from '../shared/voice-activity.helper';
import { encodeWav } from '../shared/wav-encoder.helper';
import { CONVERSATION_STOP_KEY, Conversation, ConversationKeys, ConversationStates } from './conversation.constants';
import { KC_CONVERSATION_HOST } from './conversation-host.token';
import { ConversationState } from './conversation-state.type';
import { endsSentence, isFillerOnly } from './conversation-text.helper';
import { SpeechConversationFlagService } from './speech-conversation-flag.service';

const VISIBILITY_EVENT = 'visibilitychange';
const PAGE_LEFT_EVENT = 'pagehide';
const KEY_EVENT = 'keydown';
const KEY_TARGET = 'document';
const HIDDEN_STATE: DocumentVisibilityState = 'hidden';
const PADDING_SECONDS = Conversation.SILENCE_PADDING_MS / MILLISECONDS_PER_SECOND;
const PRE_ROLL_SECONDS = PADDING_SECONDS + SpeechLimits.CAPTURE_BUFFER_SAMPLES / SpeechLimits.TARGET_SAMPLE_RATE;
const PART_SECONDS = Conversation.MAX_PART_SECONDS + Conversation.PART_MARGIN_SECONDS;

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
  private readonly errors = inject(ErrorHandler);
  private readonly handledByApp = injectErrorHandledByApp();

  private readonly stateValue = signal<ConversationState>(ConversationStates.OFF);
  private readonly levelValue = signal(0);
  private readonly message = signal<string | null>(null);
  private readonly recognitionProblem = computed(() => {
    const status = this.input.status();
    if (status === null) return SpeechErrorKeys.LOCAL_UNREACHABLE;
    return status.localRecognition === true ? null : ConversationKeys.LOCAL_ONLY;
  });
  private readonly taken = (): void => this.finish(ConversationKeys.ENDED_TAKEN);

  private readonly away = (): void => this.finish(ConversationKeys.ENDED_AWAY);

  private run = 0;
  private hearing = false;
  private attempt = 0;
  private voice: RecordingVoiceState = RECORDING_VOICE_START;
  private inSpeech = false;
  private partMs = 0;
  private quietMs = 0;
  private turnMs = 0;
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

  constructor() {
    const destroyRef = inject(DestroyRef);
    const leave = this.away;
    destroyRef.onDestroy(leave);
    const onVisibilityChange = (): void => {
      if (this.document.visibilityState === HIDDEN_STATE) leave();
    };
    const view = this.document.defaultView;
    this.document.addEventListener(VISIBILITY_EVENT, onVisibilityChange);
    view?.addEventListener(PAGE_LEFT_EVENT, leave);
    destroyRef.onDestroy(() => {
      this.document.removeEventListener(VISIBILITY_EVENT, onVisibilityChange);
      view?.removeEventListener(PAGE_LEFT_EVENT, leave);
    });
    destroyRef.onDestroy(
      inject(RendererFactory2)
        .createRenderer(null, null)
        .listen(KEY_TARGET, KEY_EVENT, (event: KeyboardEvent): void => {
          if (event.key === CONVERSATION_STOP_KEY && !isCompositionKey(event)) this.stopAnswer();
        }),
    );
    destroyRef.onDestroy(
      inject(KcShellBridgeService).onMessage((message) => {
        if (message.type === KcShellMessageType.FOLDED) leave();
        if (message.type === KcShellMessageType.SIGNED_OUT) this.finish(ConversationKeys.ENDED_SIGNED_OUT);
      }),
    );
    effect(() => {
      if (!this.front()) untracked(leave);
    });
    effect(() => {
      const language = this.language();
      untracked(() => {
        if (language !== this.turnLanguage) this.finish(ConversationKeys.ENDED_LANGUAGE);
        this.turnLanguage = language;
      });
    });
    effect(() => {
      const problem = this.recognitionProblem();
      if (problem !== null) untracked(() => this.finish(problem));
    });
    effect(() => {
      this.capture.session();
      untracked(() => {
        if (this.hearing && !this.ownsMicrophone()) this.taken();
      });
    });
    effect(() => {
      const muted = this.capture.muted();
      untracked(() => {
        if (muted && this.hearing) this.finish(mutedMicrophoneMessage().key);
      });
    });
    effect(() => {
      this.blocked();
      untracked(() => this.follow());
    });
  }

  start(): boolean {
    if (this.active() || !this.available() || !this.front() || this.document.visibilityState === HIDDEN_STATE) return false;
    const refusal = this.refusal();
    this.message.set(refusal);
    if (refusal !== null) return false;
    this.input.cancel();
    this.flag.begin(this.taken, this.away);
    const voiceWasSpeaking = this.output.speaking();
    this.output.stop();
    this.playback.keepOpen(true);
    this.playback.prime();
    this.turnLanguage = this.language();
    this.stateValue.set(ConversationStates.LISTENING);
    this.limitTimer = setTimeout(() => this.finish(ConversationKeys.ENDED_LIMIT), Conversation.MAX_DURATION_MS);
    this.follow();
    if (!voiceWasSpeaking && this.blocked() === null) void this.open();
    this.input.refresh();
    return true;
  }

  stopAnswer(): void {
    if (!this.active()) return;
    this.closeMicrophone();
    this.output.stop();
    if (this.host.busy()) this.host.stopRun();
    this.follow();
  }

  end(): void {
    if (!this.active()) return;
    this.finish(null);
    if (this.host.busy()) this.host.stopRun();
  }

  private refusal(): string | null {
    if (this.input.phase() !== 'idle') return ConversationKeys.DICTATION_PENDING;
    return this.recognitionProblem();
  }

  private finish(messageKey: string | null): void {
    if (!this.active()) return;
    this.stateValue.set(ConversationStates.OFF);
    this.closeMicrophone();
    this.clear(this.idleTimer);
    this.clear(this.limitTimer);
    this.clear(this.reopenTimer);
    this.idleTimer = this.limitTimer = this.reopenTimer = null;
    this.flag.clear(this.taken);
    this.playback.keepOpen(false);
    this.output.stop();
    this.message.set(messageKey);
  }

  private blocked(): ConversationState | null {
    if (this.host.cardOpen()) return ConversationStates.AWAITING_CLICK;
    if (this.output.speaking()) return ConversationStates.SPEAKING;
    return this.host.busy() || this.input.microphoneLocked() ? ConversationStates.THINKING : null;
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
      this.finish(started === 'cancelled' ? ConversationKeys.ENDED_TAKEN : MICROPHONE_RECORD_FAILURE_KEYS[started]);
      return;
    }
    this.capture.roll(PRE_ROLL_SECONDS);
  }

  private record(deviceId: string | null, run: number): Promise<CaptureStart> {
    const started = this.capture.start(
      deviceId,
      (bars) => {
        if (run === this.run) this.levelValue.set(bars);
      },
      () => {
        if (run === this.run) this.finish(MicrophoneRecordKeys.LOST);
      },
      PART_SECONDS,
      (rms, blockMs) => {
        if (run === this.run) this.onBlock(rms, blockMs);
      },
    );
    this.attempt = this.capture.attempt();
    return started;
  }

  private ownsMicrophone(): boolean {
    return this.capture.attempt() === this.attempt;
  }

  private closeMicrophone(): void {
    this.run++;
    this.request?.unsubscribe();
    this.request = null;
    this.waiting = [];
    this.parts = [];
    this.turnMs = 0;
    this.resetPart();
    this.levelValue.set(0);
    if (!this.hearing) return;
    this.hearing = false;
    if (this.ownsMicrophone()) this.capture.release();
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
    this.turnMs = this.inSpeech || this.recognising() || this.parts.length > 0 ? this.turnMs + blockMs : 0;
    if (this.turnMs >= Conversation.MAX_TURN_MS) this.finish(ConversationKeys.ENDED_TURN_LIMIT);
    else this.settle();
  }

  private beginPart(blockMs: number): void {
    this.inSpeech = true;
    this.partMs = blockMs;
    this.quietMs = 0;
    this.message.set(null);
    this.capture.keepAll(PART_SECONDS);
  }

  private cutPart(dropTailSeconds: number): void {
    const recording = this.capture.take(dropTailSeconds);
    if (recording === null) return;
    this.waiting.push(recording);
    this.recognise();
  }

  private recognising(): boolean {
    return this.request !== null || this.waiting.length > 0;
  }

  private recognise(): void {
    if (this.request !== null) return;
    const recording = this.waiting.shift();
    if (recording === undefined) return;
    const wav = encodeWav(recording.samples, recording.sampleRate);
    let done = false;
    const request = this.api.transcribe(new Blob([wav], { type: WAV_MEDIA_TYPE }), this.turnLanguage, false, true).subscribe({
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
        if (speechFailureKindOf(body) === SpeechFailureKind.LOCAL_ONLY) {
          this.finish(ConversationKeys.LOCAL_ONLY);
          return;
        }
        const reason = this.handledByApp(failure) ? null : speechTranscribeErrorKey(statusOf(failure), body);
        this.finish(reason ?? ConversationKeys.ENDED_RECOGNITION);
      },
    });
    if (!done) this.request = request;
  }

  private settle(): void {
    if (!this.hearing || !this.front() || this.language() !== this.turnLanguage || this.blocked() !== null) return;
    const recognising = this.recognising();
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
    this.stateValue.set(ConversationStates.THINKING);
    this.clear(this.idleTimer);
    this.idleTimer = null;
    try {
      if (!this.host.send({ text, origin: KcBarOrigin.HEARD, language: this.turnLanguage })) this.message.set(ConversationKeys.SEND_REFUSED);
    } catch (error) {
      this.finish(ConversationKeys.SEND_REFUSED);
      this.errors.handleError(error);
      return;
    }
    this.follow();
  }

  private waitForWords(): void {
    this.clear(this.idleTimer);
    this.idleTimer = setTimeout(() => this.finish(ConversationKeys.ENDED_IDLE), Conversation.IDLE_END_MS);
  }

  private clear(timer: ReturnType<typeof setTimeout> | null): void {
    if (timer !== null) clearTimeout(timer);
  }
}
