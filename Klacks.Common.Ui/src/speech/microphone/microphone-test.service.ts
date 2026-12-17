// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Logic of the card "Mikrofon & Spracherkennung Test" of the section "Sprache" of the settings page, provided by the card, so everything ends with it.
 * The microphone list (names appear after the microphone was allowed once) and the chosen microphone, which is kept in the
 * browser as a preference together with its name; it is used only while it is in the list (the list is empty before the first
 * permission, so the system default is used then). A chosen microphone that is not in the list or is gone is not forgotten:
 * the system default is used meanwhile, the picker shows the chosen one as not connected, a hint names it, and once it is in
 * the list again it is used again by itself. Only choosing the system default forgets the choice and its name; a choice made
 * before the name was kept gets its name when the list shows it. The check of four lines (secure context,
 * getUserMedia, a real microphone request, the speech recognition from the status route), each with a state and a text; it
 * does not start while a recording runs, and a recording does not start while the check runs. The recording: at most five
 * seconds (the stop command ends it earlier; a microphone that vanishes meanwhile ends it with a text instead of sending
 * silence; a muted microphone, at the start or later, ends it at once, sends nothing and says that it delivers no sound),
 * a level meter, playback, and the transcription: the recording is encoded as mono 16-bit WAV at 16 kHz, checked
 * against the size limit of the API before anything is sent, sent once in the language of the page, and the text (or "nothing
 * recognised", or the text of the failure) is shown. The recording lives in memory only: it is replaced by the next one and
 * dropped, together with the microphone, the timer and the playback, when the card ends (also while the permission is still
 * being asked). permissionResetOffered is true when the app gave KC_MIC_PERMISSION_RESET and the last microphone check failed
 * because the microphone was refused; resetPermission calls the app's reset and then runs the check again (the library itself never
 * touches the permission of the window).
 * @param devices - The microphones the browser lists
 * @param selectedDeviceId - The id of the chosen microphone as the picker shows it (listed, or shown as not connected); empty for the system default
 * @param missingDevice - The chosen microphone with its kept name while the list does not hold it; null otherwise
 * @param missingHint - The text that names the missing microphone; null while none is missing
 * @param labelsKnown - True once the browser gives names for the microphones
 * @param lines - The four lines of the check
 * @param diagnosing - True while the check runs
 * @param status - The state of the speech recognition from the last status answer; null before the first answer
 * @param speechNotConfigured - True when the speech recognition is not set up
 * @param phase - idle, starting (the permission is asked), recording or sending
 * @param level - Lit bars of the level meter
 * @param hasRecording - A recording can be played
 * @param playing - The recording is playing
 * @param quiet - The last recording was very quiet, so the card tells the owner what to do about the microphone
 * @param muted - The microphone of the last recording was muted, so the card says so instead of the quiet hint
 * @param resultText - The recognised text; an empty text means that nothing was recognised; null when there is no result
 * @param errorKey - i18n key of the text of the last failure; null when there is none
 * @param permissionResetOffered - The app can reset the refused microphone permission, and the last check found it refused
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import {
  MICROPHONE_CHECK_FAILURE_KEYS,
  MICROPHONE_RECORD_FAILURE_KEYS,
  MicrophoneCheckKeys,
  MicrophoneRecordKeys,
} from '../shared/microphone-test-keys.constants';
import { errorKeyFor, HttpStatus, injectErrorHandledByApp, KC_MIC_PERMISSION_RESET, PreferenceStorageService, statusOf } from '../../core';
import { SpeechErrorKeys } from '../shared/speech-error-keys.constants';
import { SpeechReason, SpeechLimits, WAV_MEDIA_TYPE } from '../shared/speech.constants';
import { SpeechStorageKeys } from '../shared/speech-storage-keys.constants';
import { toAudioDeviceId } from '../shared/audio-device-id.helper';
import { toAudioDeviceLabel } from '../shared/audio-device-label.helper';
import { missingMicrophoneMessage } from '../shared/microphone-message.helper';
import { speechStatusTextKey } from '../shared/speech-status-text.helper';
import { speechTranscribeErrorKey } from '../shared/speech-transcribe-error-key.helper';
import { encodeWav } from '../shared/wav-encoder.helper';
import { AudioInputDevice } from '../shared/audio-input-device.interface';
import { AudioRecording } from '../shared/audio-recording.interface';
import { DiagnosticId } from '../shared/diagnostic-id.type';
import { DiagnosticLine } from '../shared/diagnostic-line.interface';
import { DiagnosticState } from '../shared/diagnostic-state.type';
import { SpeechStatus } from '../shared/speech-status.interface';
import { StatusAnswer } from '../shared/status-answer.type';
import { TestPhase } from '../shared/test-phase.type';
import { DataSpeechService } from '../shared/data-speech.service';
import { AudioCaptureService } from '../media/audio-capture.service';
import { AudioPlaybackService } from '../media/audio-playback.service';
import { MicrophoneAccessService } from '../media/microphone-access.service';
import { LanguageService } from '../../language';

const CHECK_IDS: readonly DiagnosticId[] = ['secure-context', 'media-devices', 'microphone', 'speech'];
const INITIAL_LINES: readonly DiagnosticLine[] = CHECK_IDS.map((id) => ({ id, state: 'pending', textKey: MicrophoneCheckKeys.PENDING }));
const STATE_TEXT_KEYS: Readonly<Partial<Record<DiagnosticState, string>>> = {
  pending: MicrophoneCheckKeys.PENDING,
  running: MicrophoneCheckKeys.RUNNING,
  skipped: MicrophoneCheckKeys.SKIPPED,
};

@Injectable()
export class MicrophoneTestService {
  private readonly access = inject(MicrophoneAccessService);
  private readonly capture = inject(AudioCaptureService);
  private readonly playback = inject(AudioPlaybackService);
  private readonly api = inject(DataSpeechService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly language = inject(LanguageService).language;
  private readonly destroyRef = inject(DestroyRef);
  private readonly permissionReset = inject(KC_MIC_PERMISSION_RESET, { optional: true });
  private readonly handledByApp = injectErrorHandledByApp();

  private readonly deviceList = signal<readonly AudioInputDevice[]>([]);
  private readonly storedDeviceId = signal(toAudioDeviceId(this.storage.read(SpeechStorageKeys.AUDIO_INPUT_DEVICE)) ?? '');
  private readonly storedLabel = signal(toAudioDeviceLabel(this.storage.read(SpeechStorageKeys.AUDIO_INPUT_LABEL)) ?? '');
  private readonly lineList = signal<readonly DiagnosticLine[]>(INITIAL_LINES);
  private readonly checking = signal(false);
  private readonly statusValue = signal<SpeechStatus | null>(null);
  private readonly phaseValue = signal<TestPhase>('idle');
  private readonly levelValue = signal(0);
  private readonly recordingKept = signal(false);
  private readonly playingValue = signal(false);
  private readonly quietValue = signal(false);
  private readonly mutedValue = signal(false);
  private readonly result = signal<string | null>(null);
  private readonly error = signal<string | null>(null);
  private readonly microphoneDenied = signal(false);
  private recording: AudioRecording | null = null;
  private timer: ReturnType<typeof setTimeout> | null = null;
  private micLost = false;
  private ended = false;

  readonly devices = this.deviceList.asReadonly();
  readonly missingDevice = computed<AudioInputDevice | null>(() => {
    const stored = this.storedDeviceId();
    const listed = this.deviceList();
    if (stored === '' || listed.length === 0 || listed.some((device) => device.deviceId === stored)) return null;
    return { deviceId: stored, label: this.storedLabel() };
  });
  readonly missingHint = computed(() => {
    const missing = this.missingDevice();
    return missing === null ? null : missingMicrophoneMessage(missing.label, false);
  });
  readonly selectedDeviceId = computed(() =>
    this.missingDevice() !== null || this.deviceList().some((device) => device.deviceId === this.storedDeviceId()) ? this.storedDeviceId() : '',
  );
  readonly labelsKnown = computed(() => this.deviceList().some((device) => device.label !== ''));
  readonly lines = this.lineList.asReadonly();
  readonly diagnosing = this.checking.asReadonly();
  readonly status = this.statusValue.asReadonly();
  readonly speechNotConfigured = computed(() => this.statusValue()?.reason === SpeechReason.NOT_CONFIGURED);
  readonly phase = this.phaseValue.asReadonly();
  readonly level = this.levelValue.asReadonly();
  readonly hasRecording = this.recordingKept.asReadonly();
  readonly playing = this.playingValue.asReadonly();
  readonly quiet = this.quietValue.asReadonly();
  readonly muted = this.mutedValue.asReadonly();
  readonly resultText = this.result.asReadonly();
  readonly errorKey = this.error.asReadonly();
  readonly permissionResetOffered = computed(() => this.permissionReset !== null && this.microphoneDenied());

  constructor() {
    this.destroyRef.onDestroy(() => this.end());
    effect(() => {
      const mutedWhileRecording = this.capture.muted() && this.phaseValue() === 'recording';
      untracked(() => {
        if (mutedWhileRecording) this.failMuted();
      });
    });
  }

  start(): void {
    void this.refreshDevices();
    void this.refreshStatus();
  }

  async refreshDevices(): Promise<void> {
    const devices = await this.access.listInputs();
    if (this.ended) return;
    this.deviceList.set(devices);
    const chosen = devices.find((device) => device.deviceId === this.storedDeviceId());
    if (chosen !== undefined && chosen.label !== '') this.keepLabel(chosen.label);
  }

  selectDevice(value: string): void {
    const id = toAudioDeviceId(value);
    if (id === null) {
      this.storedDeviceId.set('');
      this.storage.remove(SpeechStorageKeys.AUDIO_INPUT_DEVICE);
      this.keepLabel(null);
      return;
    }
    const listed = this.deviceList().find((device) => device.deviceId === id);
    if (id === this.storedDeviceId() && (listed?.label ?? '') === '') return;
    this.storedDeviceId.set(id);
    this.storage.write(SpeechStorageKeys.AUDIO_INPUT_DEVICE, id);
    this.keepLabel(listed?.label ?? null);
  }

  private keepLabel(value: string | null): void {
    const label = toAudioDeviceLabel(value);
    if ((label ?? '') === this.storedLabel()) return;
    this.storedLabel.set(label ?? '');
    if (label === null) {
      this.storage.remove(SpeechStorageKeys.AUDIO_INPUT_LABEL);
    } else {
      this.storage.write(SpeechStorageKeys.AUDIO_INPUT_LABEL, label);
    }
  }

  async runCheck(): Promise<void> {
    if (this.checking() || this.phaseValue() !== 'idle') return;
    this.checking.set(true);
    this.microphoneDenied.set(false);
    this.lineList.set(INITIAL_LINES);
    const secure = this.access.isSecureContext();
    this.setLine('secure-context', secure ? 'ok' : 'failed', secure ? MicrophoneCheckKeys.SECURE_OK : MicrophoneCheckKeys.SECURE_FAILED);
    const media = this.access.hasMediaDevices();
    this.setLine('media-devices', media ? 'ok' : 'failed', media ? MicrophoneCheckKeys.MEDIA_OK : MicrophoneCheckKeys.MEDIA_FAILED);
    await this.checkMicrophone(secure && media);
    await this.checkSpeech();
    if (!this.ended) this.checking.set(false);
  }

  async resetPermission(): Promise<void> {
    if (this.permissionReset === null || this.checking() || this.phaseValue() !== 'idle') return;
    await this.permissionReset();
    if (this.ended) return;
    await this.runCheck();
  }

  async toggleRecording(): Promise<void> {
    if (this.phaseValue() === 'recording') {
      this.finishRecording();
    } else if (this.phaseValue() === 'idle' && !this.checking()) {
      await this.beginRecording();
    }
  }

  async togglePlayback(): Promise<void> {
    if (this.playingValue()) {
      this.playback.stop();
      this.playingValue.set(false);
      return;
    }
    if (this.recording === null || this.phaseValue() !== 'idle') return;
    this.playingValue.set(true);
    const started = await this.playback.play(this.recording, () => this.playingValue.set(false));
    if (started || this.ended) return;
    this.playingValue.set(false);
    this.error.set(MicrophoneRecordKeys.PLAYBACK_FAILED);
  }

  private async refreshStatus(): Promise<StatusAnswer> {
    try {
      const status = await firstValueFrom(this.api.status());
      if (!this.ended) this.statusValue.set(status);
      return { status };
    } catch (error) {
      return this.handledByApp(error) ? { failure: statusOf(error), handledByApp: true } : { failure: statusOf(error) };
    }
  }

  private async checkMicrophone(possible: boolean): Promise<void> {
    if (!possible) {
      this.setLine('microphone', 'skipped');
      return;
    }
    this.setLine('microphone', 'running');
    const result = await this.withDevice((deviceId) => this.access.probe(deviceId));
    if (this.ended) return;
    if (result === 'ok') {
      this.setLine('microphone', 'ok', MicrophoneCheckKeys.MICROPHONE_OK);
      await this.refreshDevices();
    } else {
      this.microphoneDenied.set(result === 'denied');
      this.setLine('microphone', 'failed', MICROPHONE_CHECK_FAILURE_KEYS[result]);
    }
  }

  private async checkSpeech(): Promise<void> {
    this.setLine('speech', 'running');
    const answer = await this.refreshStatus();
    if (this.ended) return;
    if ('failure' in answer) {
      if (answer.failure === HttpStatus.UNAUTHORIZED || ('handledByApp' in answer && answer.handledByApp)) {
        this.setLine('speech', 'skipped');
      } else {
        this.setLine('speech', 'failed', errorKeyFor(answer.failure, {}));
      }
      return;
    }
    const notConfigured = answer.status.reason === SpeechReason.NOT_CONFIGURED;
    const key = notConfigured ? MicrophoneCheckKeys.SPEECH_NOT_CONFIGURED : speechStatusTextKey(answer.status);
    this.setLine('speech', answer.status.ready ? 'ok' : 'failed', key ?? undefined);
  }

  private setLine(id: DiagnosticId, state: DiagnosticState, textKey?: string): void {
    const key = textKey ?? STATE_TEXT_KEYS[state] ?? MicrophoneCheckKeys.PENDING;
    this.lineList.update((lines) => lines.map((line) => (line.id === id ? { id, state, textKey: key } : line)));
  }

  private async beginRecording(): Promise<void> {
    this.playback.stop();
    this.playingValue.set(false);
    this.recording = null;
    this.recordingKept.set(false);
    this.quietValue.set(false);
    this.mutedValue.set(false);
    this.result.set(null);
    this.error.set(null);
    this.levelValue.set(0);
    this.micLost = false;
    this.phaseValue.set('starting');
    const started = await this.withDevice((deviceId) =>
      this.capture.start(
        deviceId,
        (bars) => this.levelValue.set(bars),
        () => this.onMicrophoneLost(),
      ),
    );
    if (this.ended) {
      this.capture.release();
      return;
    }
    if (started === 'cancelled') {
      this.phaseValue.set('idle');
      return;
    }
    if (started !== 'started') {
      this.phaseValue.set('idle');
      this.error.set(MICROPHONE_RECORD_FAILURE_KEYS[started]);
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
    this.phaseValue.set('recording');
    this.timer = setTimeout(() => this.finishRecording(), SpeechLimits.RECORDING_MAX_MS);
    void this.refreshDevices();
  }

  private failMuted(): void {
    this.clearTimer();
    this.capture.release();
    this.levelValue.set(0);
    this.phaseValue.set('idle');
    this.mutedValue.set(true);
  }

  private onMicrophoneLost(): void {
    this.micLost = true;
    if (this.phaseValue() === 'recording') this.failLost();
  }

  private failLost(): void {
    this.clearTimer();
    this.capture.release();
    this.levelValue.set(0);
    this.phaseValue.set('idle');
    this.error.set(MicrophoneRecordKeys.LOST);
  }

  private finishRecording(): void {
    if (this.capture.muted()) {
      this.failMuted();
      return;
    }
    this.clearTimer();
    this.levelValue.set(0);
    const recording = this.capture.stop();
    if (recording === null) {
      this.phaseValue.set('idle');
      this.error.set(MicrophoneRecordKeys.NOTHING_RECORDED);
      return;
    }
    this.recording = recording;
    this.recordingKept.set(true);
    this.quietValue.set(recording.quiet);
    this.send(recording);
  }

  private send(recording: AudioRecording): void {
    const wav = encodeWav(recording.samples, recording.sampleRate);
    if (wav.byteLength > SpeechLimits.MAX_AUDIO_BYTES) {
      this.phaseValue.set('idle');
      this.error.set(SpeechErrorKeys.TOO_LARGE);
      return;
    }
    this.phaseValue.set('sending');
    this.api
      .transcribe(new Blob([wav], { type: WAV_MEDIA_TYPE }), this.language())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (answer) => {
          this.phaseValue.set('idle');
          this.result.set(answer.text.trim());
        },
        error: (failure: unknown) => {
          this.phaseValue.set('idle');
          this.error.set(
            this.handledByApp(failure)
              ? null
              : speechTranscribeErrorKey(statusOf(failure), failure instanceof HttpErrorResponse ? failure.error : null),
          );
        },
      });
  }

  private async withDevice<TResult extends string>(open: (deviceId: string | null) => Promise<TResult>): Promise<TResult> {
    const device = this.deviceToOpen();
    const first = await open(device);
    if (device === null || first !== 'no-device' || this.ended) return first;
    return open(null);
  }

  private deviceToOpen(): string | null {
    const stored = this.storedDeviceId();
    return stored !== '' && this.deviceList().some((device) => device.deviceId === stored) ? stored : null;
  }

  private clearTimer(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
  }

  private end(): void {
    this.ended = true;
    this.clearTimer();
    this.capture.release();
    this.playback.release();
    this.recording = null;
  }
}
