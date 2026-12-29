// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Records the microphone as mono samples. start asks for the microphone (the chosen one or the system default), asks the
 * browser for a 16 kHz audio context and, when the microphone does not allow that rate (Firefox), opens the context at the
 * default rate instead; the blocks come from a ScriptProcessorNode (an AudioWorklet would need a separate script file, and the
 * page may load scripts from its own origin only), each block also reports its level as a number of lit meter bars. At most
 * the asked number of seconds (five when none is given) of samples are kept; later blocks are dropped. A rolling start keeps
 * only the newest seconds instead (the oldest blocks are dropped; the microphone listens over a spoken reply), and keepAll turns
 * it into a normal recording of the given length that keeps what was heard so far. The browser raises a quiet voice, except in a
 * rolling start, where it would raise the rest of the reply too. Each block also goes to onBlock with its
 * level and its length in milliseconds (the voice activity of the caller). When the microphone vanishes while recording (unplugged, or the
 * permission is revoked) the track ends and onLost is called once. stop ends the recording and gives the samples resampled to
 * 16 kHz, a quiet recording made louder (null when nothing was recorded). release drops everything at once (tracks, nodes, context, samples), also while the
 * microphone permission is still being asked: the stream that arrives afterwards is stopped and start answers "cancelled".
 * roll makes a running recording keep only the newest seconds until keepAll; take gives what was kept and goes on recording,
 * without its last dropTailSeconds (null when nothing is left). Nothing is kept after stop or release. session names the open recording (a signal, null while none is open), so a caller
 * can tell whether the microphone is still its own; attempt is the number the newest start opens its session with, known before
 * the microphone is open and changed by every start and release after it; busy is also true while a start still waits for the microphone. muted says
 * that the open microphone delivers no sound because it is muted (on the microphone, by a key, or in the sound settings of
 * the computer): it is read from the track when the microphone opens and follows its mute and unmute events, and it is false
 * again once the recording is stopped or released. Chrome and Edge report the mute this way; a browser that does not report
 * it leaves muted false (the samples are not checked for silence).
 * @param deviceId - The id of the chosen microphone; null for the system default
 * @param onLevel - Called with the number of lit meter bars for every block
 * @param onLost - Called once when the microphone ends on its own while the recording runs
 * @param maxSeconds - How many seconds of samples are kept; five for the profile test, 30 for the assistant bar
 * @param onBlock - Called with the level (root mean square) and the length in milliseconds of every block; null for none
 * @param rolling - Keep only the newest maxSeconds instead of the first ones
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { KcPageHoldService } from '../../core';
import { MILLISECONDS_PER_SECOND } from '../shared/speech.constants';
import { AUDIO_FIRST_CHANNEL, AUDIO_MONO_CHANNELS, SPEECH_RECORDING_SECONDS, SpeechLimits } from '../shared/speech.constants';
import { litBarCount, rmsOf } from '../shared/audio-level.helper';
import { concatSamples, resampleLinear } from '../shared/audio-samples.helper';
import { microphoneFailureOf } from '../shared/microphone-failure.helper';
import { liftQuiet } from '../shared/quiet-recording.helper';
import { AudioRecording } from '../shared/audio-recording.interface';
import { CaptureStart } from '../shared/capture-start.type';
import { audioConstraints, stopTracks } from './audio-constraints.helper';

const SILENT_GAIN = 0;

@Injectable({ providedIn: 'root' })
export class AudioCaptureService {
  private generation = 0;
  private stream: MediaStream | null = null;
  private context: AudioContext | null = null;
  private nodes: AudioNode[] = [];
  private processor: ScriptProcessorNode | null = null;
  private chunks: Float32Array[] = [];
  private collected = 0;
  private limit = 0;
  private rolling = false;
  private starting = false;
  private readonly sessionValue = signal<number | null>(null);
  private readonly mutedValue = signal(false);

  readonly session = this.sessionValue.asReadonly();
  readonly muted = this.mutedValue.asReadonly();

  constructor() {
    const release = inject(KcPageHoldService).hold(() => this.busy());
    inject(DestroyRef).onDestroy(release);
  }

  async start(
    deviceId: string | null,
    onLevel: (litBars: number) => void,
    onLost: () => void,
    maxSeconds: number = SPEECH_RECORDING_SECONDS,
    onBlock: ((rms: number, blockMs: number) => void) | null = null,
    rolling = false,
  ): Promise<CaptureStart> {
    this.release();
    this.rolling = rolling;
    const run = this.generation;
    this.starting = true;
    try {
      return await this.acquire(run, deviceId, onLevel, onLost, maxSeconds, onBlock);
    } finally {
      if (run === this.generation) this.starting = false;
    }
  }

  attempt(): number {
    return this.generation;
  }

  busy(): boolean {
    return this.stream !== null || this.starting;
  }

  keepAll(maxSeconds: number): void {
    this.rolling = false;
    if (this.context !== null) this.limit = Math.round(this.context.sampleRate * maxSeconds);
  }

  roll(seconds: number): void {
    this.rolling = true;
    if (this.context !== null) this.limit = Math.round(this.context.sampleRate * seconds);
  }

  take(dropTailSeconds: number): AudioRecording | null {
    const sampleRate = this.context?.sampleRate ?? 0;
    const samples = concatSamples(this.chunks);
    this.chunks = [];
    this.collected = 0;
    const kept = samples.subarray(0, Math.max(0, samples.length - Math.round(sampleRate * Math.max(0, dropTailSeconds))));
    return this.recordingOf(kept, sampleRate);
  }

  private async acquire(
    run: number,
    deviceId: string | null,
    onLevel: (litBars: number) => void,
    onLost: () => void,
    maxSeconds: number,
    onBlock: ((rms: number, blockMs: number) => void) | null,
  ): Promise<CaptureStart> {
    let stream: MediaStream;
    try {
      stream = await globalThis.navigator.mediaDevices.getUserMedia(audioConstraints(deviceId, !this.rolling));
    } catch (error) {
      if (run !== this.generation) return 'cancelled';
      return microphoneFailureOf(error);
    }
    if (run !== this.generation) {
      stopTracks(stream);
      return 'cancelled';
    }
    this.stream = stream;
    this.sessionValue.set(run);
    this.watch(stream, run, onLost);
    try {
      await this.open(stream, run, maxSeconds, (block, sampleRate) => {
        const rms = rmsOf(block);
        onLevel(litBarCount(rms, SpeechLimits.LEVEL_BAR_COUNT));
        onBlock?.(rms, (block.length / sampleRate) * MILLISECONDS_PER_SECOND);
      });
    } catch (error) {
      if (run !== this.generation) return 'cancelled';
      this.release();
      return microphoneFailureOf(error);
    }
    return run === this.generation ? 'started' : 'cancelled';
  }

  stop(): AudioRecording | null {
    const sampleRate = this.context?.sampleRate ?? 0;
    const samples = concatSamples(this.chunks);
    this.release();
    return this.recordingOf(samples, sampleRate);
  }

  private recordingOf(samples: Float32Array<ArrayBuffer>, sampleRate: number): AudioRecording | null {
    if (samples.length === 0 || sampleRate <= 0) return null;
    return { ...liftQuiet(resampleLinear(samples, sampleRate, SpeechLimits.TARGET_SAMPLE_RATE)), sampleRate: SpeechLimits.TARGET_SAMPLE_RATE };
  }

  release(): void {
    this.generation++;
    if (this.processor !== null) this.processor.onaudioprocess = null;
    this.processor = null;
    this.nodes.forEach((node) => node.disconnect());
    this.nodes = [];
    if (this.context !== null) void this.context.close().catch(() => undefined);
    this.context = null;
    if (this.stream !== null) {
      this.stream.getTracks().forEach((track) => {
        track.onended = null;
        track.onmute = null;
        track.onunmute = null;
      });
      stopTracks(this.stream);
    }
    this.stream = null;
    this.chunks = [];
    this.collected = 0;
    this.limit = 0;
    this.rolling = false;
    this.starting = false;
    this.sessionValue.set(null);
    this.mutedValue.set(false);
  }

  private watch(stream: MediaStream, run: number, onLost: () => void): void {
    const tracks = stream.getTracks();
    const followMute = (): void => {
      if (run === this.generation) this.mutedValue.set(tracks.some((track) => track.muted));
    };
    tracks.forEach((track) => {
      track.onended = () => {
        if (run === this.generation) onLost();
      };
      track.onmute = followMute;
      track.onunmute = followMute;
    });
    followMute();
  }

  private async open(
    stream: MediaStream,
    run: number,
    maxSeconds: number,
    onSamples: (block: Float32Array, sampleRate: number) => void,
  ): Promise<void> {
    const { context, source } = this.connect(stream);
    this.context = context;
    await context.resume();
    if (run !== this.generation) return;
    const processor = context.createScriptProcessor(SpeechLimits.CAPTURE_BUFFER_SAMPLES, AUDIO_MONO_CHANNELS, AUDIO_MONO_CHANNELS);
    this.limit = Math.round(context.sampleRate * maxSeconds);
    processor.onaudioprocess = (event: AudioProcessingEvent) => {
      const block = event.inputBuffer.getChannelData(AUDIO_FIRST_CHANNEL);
      this.collect(block);
      onSamples(block, context.sampleRate);
    };
    const silence = context.createGain();
    silence.gain.value = SILENT_GAIN;
    source.connect(processor);
    processor.connect(silence);
    silence.connect(context.destination);
    this.processor = processor;
    this.nodes = [source, processor, silence];
  }

  private collect(block: Float32Array): void {
    if (this.rolling) {
      this.chunks.push(new Float32Array(block));
      this.collected += block.length;
      while (this.chunks.length > 1 && this.collected - this.chunks[0].length >= this.limit) this.collected -= this.chunks.shift()?.length ?? 0;
      return;
    }
    const room = this.limit - this.collected;
    if (room <= 0) return;
    const part = block.length > room ? block.subarray(0, room) : block;
    this.chunks.push(new Float32Array(part));
    this.collected += part.length;
  }

  private connect(stream: MediaStream): { context: AudioContext; source: MediaStreamAudioSourceNode } {
    let context: AudioContext | null = null;
    try {
      context = new AudioContext({ sampleRate: SpeechLimits.TARGET_SAMPLE_RATE });
      return { context, source: context.createMediaStreamSource(stream) };
    } catch {
      if (context !== null) void context.close().catch(() => undefined);
      const fallback = new AudioContext();
      return { context: fallback, source: fallback.createMediaStreamSource(stream) };
    }
  }
}
