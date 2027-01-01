// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Headless microphone of an app's input bar; the app provides it where its bar lives and draws the icon, the level and the texts
 * itself. press is the click on its icon: it ends a running recording, else it switches the talk mode on or off (kept in this
 * browser; refused, the reason is shown and it stays off), and on a phone or tablet, which has no space bar to hold, it records
 * like toggle. While the talk mode is on, talk starts a recording when the owner holds the space bar (see kcHoldToTalk) and endTalk
 * sends it when the key is let go; while the key is held no pause ends it, and a key let go before the microphone was open, or a
 * moment after, drops it. toggle starts a recording (with the microphone chosen in the microphone test card, else the system
 * default), a second toggle ends it and sends it once to the speech recognition in the page language, asking for the AI
 * correction (the server decides whether it runs and says in correction how it went); the recognised text goes out through
 * transcripts with the text before the local smoothing (when the server smoothed it) and the correction outcome, and an empty
 * text gives a hint instead. lastCorrection keeps the outcome of the last text and uncorrected is true when the correction timed
 * out or failed, so the bar can mark the text for a check; the mark is cleared when the next recording begins, and by
 * resetCorrection, which the app calls once it has sent the text (the mark then belongs to no text any more). The bar never waits
 * for the correction: phase "sending" must not disable the app's field, the owner keeps typing while the text is on its way.
 * follow switches the talk mode on or off as that click would, for a client shell that has one microphone switch for all apps:
 * without a message when the microphone refuses, never while a recording runs or the recognition is unavailable, and not on
 * while the input is locked or another recording holds the microphone.
 * A recording ends by itself after 30 seconds, and after a pause (the speech pause of the preferences of this browser) once speech
 * was heard; it is then sent like after the second toggle. cancel (Esc, the end of the bar, a new page language) drops it without
 * sending anything. When the document is hidden (the window of the bar is folded away) a running recording ends and is sent like after
 * the second toggle, so what was said arrives in the field, and a recording that is still starting is dropped. kc-bar ends it the same way (endForHiddenBar) when the bar itself is no longer on the screen, and a running conversation mode ends with it; it also stops listening for a speech interruption, the answer is still read, and it listens again only once the bar is shown (barShown). A hidden window also stops the listening for a speech interruption and opens none, so nothing said near a folded window starts a recording. Before a recording starts the voice of the app (SpeechOutputController) stops, so it is never recorded and a
 * synthesis that answers later is dropped; then the app's KC_SPEECH_INPUT_HOOKS beforeRecording runs, if the app gave any. The audio lives in memory only, until it is sent. The icon is offered only while the
 * recognition is ready (refresh asks the status route; while a conversation runs a failed question is asked twice more before the
 * status counts as unknown). When the chosen microphone is not connected, the recording uses the
 * system default and the message names the missing microphone (by the name kept with the choice, else in general words); a start
 * that was dropped meanwhile (a key let go, cancel) never falls back and never opens the system default. A recording whose
 * microphone is muted, at the start or later, ends at once, sends nothing and says that the microphone delivers no sound and
 * where the mute may be; when the system default stood in for a missing microphone, one text says both.
 * With speech interruption on (off by default), the microphone listens while the app's voice reads an answer
 * (SpeechOutputController.answering) and the recognition is ready, the microphone is already allowed (it never asks for the
 * permission in the middle of a reply) and no other recording holds or opens it: it keeps only the last moment in memory and sends
 * nothing. Speech above the raised threshold in every block for long enough stops the voice and turns the listening into a normal
 * recording that keeps the start of the sentence; only answers count, never a sample sentence or a text read aloud. The listening
 * ends with the switch, with cancel and when the page locks the input (lockMicrophone) at once, and 500 ms after the voice stopped (a short stall of the answer does not close and
 * reopen the microphone); listening says that the microphone listens and is still its own, for the icon of the bar. While the
 * microphone only listens, a missing or muted microphone is ignored and nothing is shown (a muted microphone hears no speech, so it
 * never interrupts); a recording begun by interrupting names them like any other, and runs the app's beforeRecording too, after
 * the voice stopped.
 * While a conversation mode runs nothing listens for a speech interruption, and a recording the person starts ends the mode.
 * When the client shell reports that the bar was folded, the voice stops and a recording ends as for a hidden window.
 * @param status - What the status route said last; null before the first answer or when it failed
 * @param available - The recognition is ready
 * @param microphoneLocked - The page wants no recording now (see lockMicrophone)
 * @param phase - idle, starting (the permission is asked), recording or sending
 * @param level - Lit bars of the level meter
 * @param messageKey - i18n key of the last hint or failure; null when there is none
 * @param messageParams - The values the text of messageKey names (the name of the missing microphone)
 * @param talkMode - The talk mode is on, on a computer
 * @param talkModeOffered - The icon switches the talk mode (not on a phone or tablet)
 * @param lastCorrection - How the correction of the last recognised text went; null before the first text and once a new recording begins
 * @param uncorrected - The last text came back without the correction it asked for (timed out or failed)
 * @param listening - The microphone listens during a spoken answer (speech interruption)
 * @param localUnreachable - The local speech service did not answer (the status said so, or a recording came back 502 Unreachable,
 *   which the server answers only for a local model); the bar shows kc-speech-local-unreachable-hint, which offers the model choice.
 *   The controller never switches to a cloud model and never sends a recording again; the mark (and its text in messageKey) goes
 *   away with the next recording, with clearMessage and with a status that says anything else
 * @param transcripts - Each recognised text, with the text before the smoothing or null, and the correction outcome
 */
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { retry, Subject, Subscription, throwError, timer } from 'rxjs';
import { SpeechUseService } from '../shared/speech-use.service';
import { injectErrorHandledByApp, KC_SPEECH_INPUT_HOOKS, KcShellBridgeService, KcShellMessageType, PreferenceStorageService, statusOf, UiLanguage } from '../../core';
import { LanguageService } from '../../language';
import { Conversation } from '../conversation/conversation.constants';
import { SpeechConversationFlagService } from '../conversation/speech-conversation-flag.service';
import { AudioCaptureService } from '../media/audio-capture.service';
import { MicrophoneAccessService } from '../media/microphone-access.service';
import { SpeechOutputController } from '../output/speech-output.controller';
import { SpeechInputPreferencesService } from '../settings/speech-input-preferences.service';
import { toAudioDeviceId } from '../shared/audio-device-id.helper';
import { toAudioDeviceLabel } from '../shared/audio-device-label.helper';
import { CaptureStart } from '../shared/capture-start.type';
import { DataSpeechService } from '../shared/data-speech.service';
import { isHandheldDevice } from '../shared/handheld-device.helper';
import { missingMicrophoneMessage, mutedMicrophoneMessage } from '../shared/microphone-message.helper';
import { MicrophoneMessage } from '../shared/microphone-message.interface';
import { MICROPHONE_RECORD_FAILURE_KEYS, MicrophoneRecordKeys } from '../shared/microphone-test-keys.constants';
import { RecognisedSpeech } from '../shared/recognised-speech.interface';
import { nextRecordingVoice, RECORDING_VOICE_START, voiceAfterInterruption } from '../shared/recording-voice.helper';
import { RecordingVoiceState } from '../shared/recording-voice-state.interface';
import { SpeechCorrection } from '../shared/speech-correction.type';
import { SpeechErrorKeys } from '../shared/speech-error-keys.constants';
import { SpeechInput, SpeechInputKeys, TalkKey, VoiceActivity } from '../shared/speech-input.constants';
import { SpeechStatus } from '../shared/speech-status.interface';
import { SpeechStorageKeys } from '../shared/speech-storage-keys.constants';
import { isLocalUnreachable } from '../shared/local-unreachable.helper';
import { speechTranscribeErrorKey } from '../shared/speech-transcribe-error-key.helper';
import { MILLISECONDS_PER_SECOND, SpeechCorrectionOutcome, SpeechLimits, SpeechReason, WAV_MEDIA_TYPE } from '../shared/speech.constants';
import { TestPhase } from '../shared/test-phase.type';
import { bargeInConfirmed, nextVoiceActivity, pauseEndsRecording, VOICE_ACTIVITY_START } from '../shared/voice-activity.helper';
import { KcFrontService } from '../../frame/outside/kc-front.service';
import { VoiceActivityState } from '../shared/voice-activity-state.interface';
import { encodeWav } from '../shared/wav-encoder.helper';

const LISTEN_WINDOW_SECONDS = (VoiceActivity.PRE_ROLL_MS + VoiceActivity.BARGE_IN_MIN_SPEECH_MS) / MILLISECONDS_PER_SECOND;
const BARGE_IN_THRESHOLD = VoiceActivity.ONSET_RMS * VoiceActivity.BARGE_IN_THRESHOLD_FACTOR;
const NO_PARAMS: Readonly<Record<string, string>> = {};
const UNCORRECTED: ReadonlySet<SpeechCorrection> = new Set<SpeechCorrection>([
  SpeechCorrectionOutcome.UNCORRECTED_TIMEOUT,
  SpeechCorrectionOutcome.UNCORRECTED_ERROR,
]);

@Injectable()
export class SpeechInputController {
  private readonly front = inject(KcFrontService).front;
  private readonly api = inject(DataSpeechService);
  private readonly document = inject(DOCUMENT);
  private readonly browser = this.document.defaultView?.navigator;
  private readonly capture = inject(AudioCaptureService);
  private readonly access = inject(MicrophoneAccessService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly language = inject(LanguageService).language;
  private readonly hooks = inject(KC_SPEECH_INPUT_HOOKS, { optional: true });
  private readonly output = inject(SpeechOutputController);
  private readonly speechUse = inject(SpeechUseService);
  private readonly preferences = inject(SpeechInputPreferencesService);
  private readonly conversation = inject(SpeechConversationFlagService);
  private readonly handledByApp = injectErrorHandledByApp();

  private readonly statusValue = signal<SpeechStatus | null>(null);
  private readonly phaseValue = signal<TestPhase>('idle');
  private readonly levelValue = signal(0);
  private readonly message = signal<string | null>(null);
  private readonly params = signal<Readonly<Record<string, string>>>(NO_PARAMS);
  private readonly correction = signal<SpeechCorrection | null>(null);
  private readonly localDown = signal(false);
  private readonly locked = signal(false);
  private fellBack = false;
  private timer: ReturnType<typeof setTimeout> | null = null;
  private request: Subscription | null = null;
  private statusRequest: Subscription | null = null;
  private run = 0;
  private micLost = false;
  private failureCount = 0;
  private lastLanguage: UiLanguage | null = null;
  private activity: VoiceActivityState = VOICE_ACTIVITY_START;
  private voice: RecordingVoiceState = RECORDING_VOICE_START;
  private monitoring = false;
  private held = false;
  private recordingSince = 0;
  private listenOpening = false;
  private lingerTimer: ReturnType<typeof setTimeout> | null = null;
  private readonly listenSession = signal<number | null>(null);

  readonly status = this.statusValue.asReadonly();
  readonly microphoneLocked = this.locked.asReadonly();
  readonly available = computed(() => this.statusValue()?.ready === true);
  /** Speech input is off only because a shared cloud service waits for the owner's consent. */
  readonly consentNeeded = computed(() => !this.available() && this.statusValue()?.cloudConsentNeeded === true);
  /** No local speech service and nothing else chosen: the owner has to choose one in the settings. */
  readonly choiceNeeded = computed(() => !this.available() && !this.consentNeeded() && this.statusValue()?.reason === SpeechReason.NO_LOCAL_SERVICE);
  readonly phase = this.phaseValue.asReadonly();
  readonly level = this.levelValue.asReadonly();
  readonly talkModeOffered = !isHandheldDevice(this.browser?.userAgent ?? '', this.browser?.maxTouchPoints ?? 0);
  readonly talkMode = computed(() => this.talkModeOffered && this.preferences.talkMode());
  readonly messageKey = this.message.asReadonly();
  readonly messageParams = this.params.asReadonly();
  readonly lastCorrection = this.correction.asReadonly();
  readonly uncorrected = computed(() => {
    const correction = this.correction();
    return correction !== null && UNCORRECTED.has(correction);
  });
  readonly listening = computed(() => {
    const session = this.listenSession();
    return session !== null && this.capture.session() === session;
  });
  readonly localUnreachable = this.localDown.asReadonly();
  /** A conversation mode runs; the bar then looks whether it is still on the screen, also while no microphone is open. */
  readonly conversationRuns = this.conversation.active;
  private readonly unseen = signal(false);
  /** Its bar was found gone and has not been shown since: nothing listens for a speech interruption. */
  readonly barUnseen = this.unseen.asReadonly();
  readonly transcripts = new Subject<RecognisedSpeech>();

  constructor() {
    const destroyRef = inject(DestroyRef);
    destroyRef.onDestroy(() => this.cancel());
    const onVisibilityChange = (): void => this.onVisibilityChange();
    this.document.addEventListener('visibilitychange', onVisibilityChange);
    destroyRef.onDestroy(() => this.document.removeEventListener('visibilitychange', onVisibilityChange));
    const leaveShell = inject(KcShellBridgeService).onMessage((message) => {
      if (message.type !== KcShellMessageType.FOLDED) return;
      this.output.stop();
      this.leaveBar();
    });
    destroyRef.onDestroy(leaveShell);
    effect(() => {
      if (this.front()) return;
      untracked(() => {
        this.held = false;
        this.leaveBar();
      });
    });
    effect(() => {
      const language = this.language();
      untracked(() => {
        if (this.lastLanguage !== null && this.lastLanguage !== language) this.cancel();
        this.lastLanguage = language;
      });
    });
    effect(() => {
      const bargeIn = this.front() && this.preferences.bargeIn() && this.available() && !this.locked() && !this.conversation.active() && !this.unseen();
      const answering = this.output.answering();
      untracked(() => {
        if (bargeIn && answering) {
          this.clearLinger();
          void this.listen();
        } else if (bargeIn) {
          this.lingerThenStop();
        } else {
          this.stopListening();
        }
      });
    });
    effect(() => {
      const mutedWhileRecording = this.capture.muted() && this.phaseValue() === 'recording';
      untracked(() => {
        if (mutedWhileRecording) this.failMuted();
      });
    });
  }

  refresh(): void {
    this.statusRequest?.unsubscribe();
    const asked = this.api.status().pipe(
      retry({
        count: Conversation.STATUS_RETRIES,
        delay: (error: unknown) => (this.conversation.active() ? timer(Conversation.STATUS_RETRY_DELAY_MS) : throwError(() => error)),
      }),
    );
    this.statusRequest = asked.subscribe({
      next: (status) => {
        this.statusValue.set(status);
        this.preferences.adopt(status.pauseMs);
        this.markLocalDown(status.reason === SpeechReason.UNREACHABLE);
      },
      error: () => {
        this.statusValue.set(null);
        this.markLocalDown(false);
      },
    });
  }

  toggle(): void {
    if (this.phaseValue() === 'recording') {
      this.finish();
    } else if (this.phaseValue() === 'idle') {
      void this.begin();
    }
  }

  press(): void {
    if (this.phaseValue() === 'recording' || !this.talkModeOffered) {
      this.toggle();
    } else if (this.phaseValue() === 'idle') {
      void this.switchTalkMode();
    }
  }

  /** True when the click's way to the wanted state was taken. */
  follow(on: boolean): boolean {
    if (!this.talkModeOffered || this.talkMode() === on || !this.available() || this.localDown() || this.phaseValue() !== 'idle') return false;
    if (on && (this.locked() || (this.capture.busy() && !this.listening()))) return false;
    void this.preferences.switchTalkMode(on);
    return true;
  }

  talk(): void {
    if (!this.talkMode() || this.phaseValue() !== 'idle') return;
    this.held = true;
    void this.begin();
  }

  endTalk(): void {
    if (!this.held) return;
    this.held = false;
    if (this.phaseValue() === 'recording' && Date.now() - this.recordingSince >= TalkKey.MIN_RECORDING_MS) {
      this.finish();
    } else if (this.phaseValue() !== 'sending') {
      this.cancel();
    }
  }

  /**
   * How often a recording of this controller was lost: no recording, no recognition, or given up before its text
   * arrived. An empty text is not counted.
   */
  failures(): number {
    return this.failureCount;
  }

  /** The page wants no recording: nothing listens for a speech interruption until it unlocks again. */
  lockMicrophone(locked: boolean): void {
    this.locked.set(locked);
    if (!locked) return;
    this.stopListening();
    if (this.phaseValue() === 'starting') this.cancel();
  }

  clearMessage(): void {
    this.setMessage(null);
    this.localDown.set(false);
  }

  resetCorrection(): void {
    this.correction.set(null);
  }

  cancel(): void {
    this.held = false;
    this.stopListening();
    this.run++;
    this.clearTimer();
    this.request?.unsubscribe();
    this.request = null;
    if (this.phaseValue() !== 'idle') {
      this.failureCount++;
      this.capture.release();
    }
    this.levelValue.set(0);
    this.phaseValue.set('idle');
  }

  private onVisibilityChange(): void {
    if (this.document.visibilityState === 'hidden') this.leaveBar();
  }

  /** kc-bar found itself gone from the screen: ends as leaveBar does, and nothing listens for an interruption until barShown. */
  endForHiddenBar(): void {
    this.unseen.set(true);
    this.leaveBar();
  }

  barShown(): void {
    this.unseen.set(false);
  }

  /** The bar the person sees is gone: what was said is recognised into its field, a recording still starting is dropped. */
  private leaveBar(): void {
    this.conversation.leave();
    this.stopListening();
    if (this.phaseValue() === 'recording') {
      this.finish();
    } else if (this.phaseValue() === 'starting') {
      this.cancel();
    }
  }

  private markLocalDown(down: boolean): void {
    this.localDown.set(down);
    if (!down && this.message() === SpeechErrorKeys.LOCAL_UNREACHABLE) this.setMessage(null);
  }

  private async switchTalkMode(): Promise<void> {
    this.setMessage(null);
    const answer = await this.preferences.switchTalkMode(!this.preferences.talkMode());
    if (answer !== 'ok') this.setMessage(MICROPHONE_RECORD_FAILURE_KEYS[answer]);
  }

  private async begin(): Promise<void> {
    if (this.locked() || !this.front()) {
      this.held = false;
      return;
    }
    this.conversation.end();
    this.stopListening();
    this.speechUse.note();
    this.output.stop();
    this.hooks?.beforeRecording();
    this.voice = RECORDING_VOICE_START;
    this.correction.set(null);
    this.setMessage(null);
    this.localDown.set(false);
    this.levelValue.set(0);
    this.micLost = false;
    this.phaseValue.set('starting');
    const run = ++this.run;
    const started = await this.open(run);
    if (run !== this.run) return;
    if (started !== 'started') {
      this.held = false;
      this.phaseValue.set('idle');
      if (started !== 'cancelled') this.setMessage(MICROPHONE_RECORD_FAILURE_KEYS[started]);
      return;
    }
    if (this.micLost) {
      this.failLost();
      return;
    }
    if (this.capture.muted()) {
      this.failMuted();
      return;
    }
    this.showFallback();
    this.recordingSince = Date.now();
    this.phaseValue.set('recording');
    this.timer = setTimeout(() => this.finish(), SpeechInput.RECORDING_SECONDS * MILLISECONDS_PER_SECOND);
  }

  private async listen(): Promise<void> {
    if (this.locked() || !this.front() || this.monitoring || this.phaseValue() !== 'idle' || this.capture.busy() || this.conversation.active() || this.document.visibilityState === 'hidden') return;
    this.monitoring = true;
    this.activity = VOICE_ACTIVITY_START;
    const run = ++this.run;
    const granted = await this.access.microphoneGranted();
    if (run !== this.run) return;
    if (!granted || this.capture.busy()) {
      this.monitoring = false;
      return;
    }
    this.listenOpening = true;
    const started = await this.open(run, true);
    this.listenOpening = false;
    if (run !== this.run) return;
    if (started !== 'started') {
      this.monitoring = false;
      return;
    }
    this.listenSession.set(this.capture.session());
  }

  private lingerThenStop(): void {
    if (!this.monitoring || this.lingerTimer !== null) return;
    this.lingerTimer = setTimeout(() => this.stopListening(), SpeechInput.LISTEN_LINGER_MS);
  }

  private clearLinger(): void {
    if (this.lingerTimer !== null) clearTimeout(this.lingerTimer);
    this.lingerTimer = null;
  }

  private stopListening(): void {
    this.clearLinger();
    if (!this.monitoring) return;
    this.monitoring = false;
    this.run++;
    const session = this.listenSession();
    if (session !== null ? this.capture.session() === session : this.listenOpening) this.capture.release();
    this.listenOpening = false;
    this.listenSession.set(null);
  }

  private bargeIn(): void {
    if (this.locked()) return;
    this.clearTimer();
    this.clearLinger();
    this.monitoring = false;
    this.listenSession.set(null);
    this.voice = voiceAfterInterruption(this.activity);
    this.correction.set(null);
    this.capture.keepAll(SpeechInput.RECORDING_SECONDS + LISTEN_WINDOW_SECONDS);
    this.showFallback();
    this.micLost = false;
    this.phaseValue.set('recording');
    this.timer = setTimeout(() => this.finish(), SpeechInput.RECORDING_SECONDS * MILLISECONDS_PER_SECOND);
    this.output.stop();
    this.hooks?.beforeRecording();
  }

  private onBlock(rms: number, blockMs: number): void {
    if (this.monitoring) {
      this.activity = nextVoiceActivity(this.activity, rms, BARGE_IN_THRESHOLD, blockMs, VoiceActivity.BARGE_IN_RELEASE_FACTOR);
      if (bargeInConfirmed(this.activity)) this.bargeIn();
      return;
    }
    if (this.phaseValue() !== 'recording') return;
    this.voice = nextRecordingVoice(this.voice, rms, blockMs);
    if (!this.held && pauseEndsRecording(this.voice.activity, this.preferences.pauseMs())) this.finish();
  }

  private async open(run: number, rolling = false): Promise<CaptureStart> {
    const stored = toAudioDeviceId(this.storage.read(SpeechStorageKeys.AUDIO_INPUT_DEVICE));
    this.fellBack = false;
    const first = await this.start(stored, rolling);
    if (stored === null || first !== 'no-device') return first;
    if (run !== this.run) return 'cancelled';
    this.fellBack = true;
    return this.start(null, rolling);
  }

  private start(deviceId: string | null, rolling: boolean): Promise<CaptureStart> {
    return this.capture.start(
      deviceId,
      (bars) => {
        if (!this.monitoring) this.levelValue.set(bars);
      },
      () => this.onMicrophoneLost(),
      rolling ? LISTEN_WINDOW_SECONDS : SpeechInput.RECORDING_SECONDS,
      (rms, blockMs) => this.onBlock(rms, blockMs),
      rolling,
    );
  }

  private onMicrophoneLost(): void {
    if (this.monitoring) {
      this.stopListening();
      return;
    }
    this.micLost = true;
    if (this.phaseValue() === 'recording') this.failLost();
  }

  private failLost(): void {
    this.held = false;
    this.run++;
    this.clearTimer();
    this.capture.release();
    this.levelValue.set(0);
    this.failureCount++;
    this.phaseValue.set('idle');
    this.setMessage(MicrophoneRecordKeys.LOST);
  }

  private failMuted(): void {
    this.held = false;
    this.run++;
    this.clearTimer();
    this.capture.release();
    this.levelValue.set(0);
    this.failureCount++;
    this.phaseValue.set('idle');
    this.say(this.fellBack ? missingMicrophoneMessage(this.storedLabel(), true) : mutedMicrophoneMessage());
  }

  private showFallback(): void {
    if (this.fellBack) {
      this.say(missingMicrophoneMessage(this.storedLabel(), false));
    } else {
      this.setMessage(null);
    }
  }

  private storedLabel(): string | null {
    return toAudioDeviceLabel(this.storage.read(SpeechStorageKeys.AUDIO_INPUT_LABEL));
  }

  private say(message: MicrophoneMessage): void {
    this.setMessage(message.key, message.params);
  }

  private setMessage(key: string | null, params: Readonly<Record<string, string>> = NO_PARAMS): void {
    this.message.set(key);
    this.params.set(params);
  }

  private finish(): void {
    if (this.capture.muted()) {
      this.failMuted();
      return;
    }
    this.held = false;
    this.clearTimer();
    this.levelValue.set(0);
    const recording = this.capture.stop();
    if (recording === null) {
      this.failureCount++;
      this.phaseValue.set('idle');
      this.setMessage(MicrophoneRecordKeys.NOTHING_RECORDED);
      return;
    }
    const wav = encodeWav(recording.samples, recording.sampleRate);
    if (wav.byteLength > SpeechLimits.MAX_AUDIO_BYTES) {
      this.failureCount++;
      this.phaseValue.set('idle');
      this.setMessage(SpeechErrorKeys.TOO_LARGE);
      return;
    }
    this.phaseValue.set('sending');
    this.request = this.api.transcribe(new Blob([wav], { type: WAV_MEDIA_TYPE }), this.language(), true).subscribe({
      next: (answer) => {
        this.request = null;
        this.phaseValue.set('idle');
        const text = answer.text.trim();
        if (text === '') {
          this.setMessage(SpeechInputKeys.NOTHING_RECOGNISED);
        } else {
          this.correction.set(answer.correction);
          this.transcripts.next({ text, beforeCleanup: answer.beforeCleanup?.trim() || null, correction: answer.correction });
        }
      },
      error: (failure: unknown) => {
        this.request = null;
        this.failureCount++;
        this.phaseValue.set('idle');
        if (this.handledByApp(failure)) {
          this.setMessage(null);
          return;
        }
        const body = failure instanceof HttpErrorResponse ? failure.error : null;
        const localDown = isLocalUnreachable(statusOf(failure), body);
        this.localDown.set(localDown);
        this.setMessage(localDown ? SpeechErrorKeys.LOCAL_UNREACHABLE : speechTranscribeErrorKey(statusOf(failure), body));
      },
    });
  }

  private clearTimer(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
  }
}
