// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Plays spoken pieces one after the other through the Web Audio API (an audio element with a blob address would be blocked by
 * the Content-Security-Policy of the page, which has no media-src). prime opens and resumes the audio context (an open one the
 * browser or the system has interrupted is resumed again) and must be
 * called synchronously inside the click or key handler of the owner (the autoplay policy of the browser); primeRunning does the same
 * and then waits at most AUDIO_RESUME_WAIT_MS for the context to really run (false when the browser keeps it suspended or has not
 * resumed it by then, so a late resume can never start speech minutes later; the caller then stops the queue); enqueue decodes the
 * WAV bytes of one piece and plays it when nothing plays, or after the pieces before it with a short gap; a piece that cannot
 * be decoded is dropped and counted, never printed. stop ends everything at once, closes the context and ignores any piece
 * that is still being decoded; enqueue without a primed context does nothing. onIdle sets the one function that is called each
 * time the queue ran empty on its own (not after stop). done, given with a piece, is called once with what became of it: played to its
 * end, stopped, or unheard. When the first piece was started and the audio does not run within AUDIO_START_LIMIT_MS (the browser keeps
 * it closed; the piece would then start at some later click), all pieces are unheard, the function of onBlocked is called and the queue
 * stops; an interruption after the audio ran is waited out. While keepOpen is
 * on, stop ends the speech but keeps the audio open, so a later answer can speak without a click. Nothing is kept after stop.
 * @param playing - A piece is playing or the gap before the next one runs
 * @param pending - Number of pieces that wait for their turn or are being decoded
 * @param dropped - Number of pieces that could not be decoded since the last prime
 * @param wav - The bytes of one WAV file
 * @param done - Called once with how the piece ended
 * @param handler - Called when the last piece ended and nothing else is waiting or being decoded; for onBlocked, when the audio did not run
 */
import { Injectable, signal } from '@angular/core';
import { SpeechHeard } from '../shared/speech-heard.type';
import { SpeechOutput } from '../shared/speech-output.constants';
import { SpeechPiece } from './speech-piece.interface';

@Injectable({ providedIn: 'root' })
export class SpeechPlaybackQueueService {
  readonly playing = signal(false);
  readonly pending = signal(0);
  readonly dropped = signal(0);

  private context: AudioContext | null = null;
  private generation = 0;
  private queue: SpeechPiece[] = [];
  /** Every piece whose end was not told yet: being decoded, waiting or playing. */
  private readonly open = new Set<SpeechPiece>();
  private playingPiece: SpeechPiece | null = null;
  private source: AudioBufferSourceNode | null = null;
  private gapTimer: ReturnType<typeof setTimeout> | null = null;
  private decoding = 0;
  private held = false;
  private idleHandler: (() => void) | null = null;
  private blockedHandler: (() => void) | null = null;
  private startLimit: ReturnType<typeof setTimeout> | null = null;
  /** The audio ran since the last stop, so a later silence is an interruption and not a closed audio. */
  private ran = false;

  keepOpen(keep: boolean): void {
    this.held = keep;
    if (!keep) this.stop();
  }

  onIdle(handler: (() => void) | null): void {
    this.idleHandler = handler;
  }

  onBlocked(handler: (() => void) | null): void {
    this.blockedHandler = handler;
  }

  prime(): boolean {
    if (this.context !== null) {
      if (this.context.state !== 'running') void this.context.resume().catch(() => undefined);
      return true;
    }
    try {
      const context = new AudioContext();
      this.context = context;
      this.dropped.set(0);
      void context.resume().catch(() => undefined);
      return true;
    } catch {
      this.context = null;
      return false;
    }
  }

  async primeRunning(): Promise<boolean> {
    if (!this.prime()) return false;
    const context = this.context;
    if (context === null) return false;
    let timer: ReturnType<typeof setTimeout> | undefined;
    try {
      const resumed = await Promise.race([
        context.resume().then(
          () => true,
          () => false,
        ),
        new Promise<boolean>((resolve) => {
          timer = setTimeout(() => resolve(false), SpeechOutput.AUDIO_RESUME_WAIT_MS);
        }),
      ]);
      return resumed && this.context === context && context.state === 'running';
    } finally {
      clearTimeout(timer);
    }
  }

  async enqueue(wav: ArrayBuffer, done?: (heard: SpeechHeard) => void): Promise<void> {
    const context = this.context;
    if (context === null) {
      done?.('unheard');
      return;
    }
    const run = this.generation;
    const piece: SpeechPiece = { done, buffer: null };
    this.open.add(piece);
    this.decoding++;
    this.syncPending();
    try {
      piece.buffer = await context.decodeAudioData(wav);
    } catch {
      if (run !== this.generation) return;
      this.decoding--;
      this.syncPending();
      this.drop(piece);
      this.finishIfIdle();
      return;
    }
    if (run !== this.generation) return;
    this.decoding--;
    this.queue.push(piece);
    this.syncPending();
    if (this.source === null && this.gapTimer === null) this.playNext(context);
  }

  stop(): void {
    this.generation++;
    this.clearGap();
    this.endStartWait();
    this.ran = false;
    this.endSource();
    this.queue = [];
    this.decoding = 0;
    this.syncPending();
    this.playing.set(false);
    if (!this.held) {
      if (this.context !== null) void this.context.close().catch(() => undefined);
      this.context = null;
    }
    this.tellOpen('stopped');
  }

  private playNext(context: AudioContext): void {
    const piece = this.queue.shift();
    this.syncPending();
    if (piece === undefined) {
      this.playing.set(false);
      this.finishIfIdle();
      return;
    }
    try {
      const source = context.createBufferSource();
      source.buffer = piece.buffer;
      source.connect(context.destination);
      source.onended = () => this.onEnded(context, source);
      this.source = source;
      this.playingPiece = piece;
      this.playing.set(true);
      source.start();
      this.awaitStart(context);
    } catch {
      this.endSource();
      this.drop(piece);
      this.playNext(context);
    }
  }

  private onEnded(context: AudioContext, source: AudioBufferSourceNode): void {
    if (this.source !== source) return;
    const piece = this.playingPiece;
    this.endStartWait();
    this.ran = true;
    this.endSource();
    if (piece !== null) this.tell(piece, 'played');
    if (this.queue.length === 0) {
      this.playing.set(false);
      this.finishIfIdle();
      return;
    }
    this.gapTimer = setTimeout(() => {
      this.gapTimer = null;
      this.playNext(context);
    }, SpeechOutput.SENTENCE_GAP_MS);
  }

  /** Only the first piece after a stop is watched. */
  private awaitStart(context: AudioContext): void {
    if (this.ran || this.startLimit !== null) return;
    const noteRunning = (): void => {
      if (context.state !== 'running') return;
      this.endStartWait();
      this.ran = true;
    };
    context.onstatechange = noteRunning;
    this.startLimit = setTimeout(() => {
      noteRunning();
      if (!this.ran) this.giveUp();
    }, SpeechOutput.AUDIO_START_LIMIT_MS);
    noteRunning();
  }

  private endStartWait(): void {
    if (this.startLimit !== null) clearTimeout(this.startLimit);
    this.startLimit = null;
    if (this.context !== null) this.context.onstatechange = null;
  }

  private giveUp(): void {
    this.tellOpen('unheard');
    this.blockedHandler?.();
    this.stop();
  }

  private drop(piece: SpeechPiece): void {
    this.dropped.update((count) => count + 1);
    this.tell(piece, 'unheard');
  }

  private tell(piece: SpeechPiece, heard: SpeechHeard): void {
    if (this.open.delete(piece)) piece.done?.(heard);
  }

  private tellOpen(heard: SpeechHeard): void {
    [...this.open].forEach((piece) => this.tell(piece, heard));
  }

  private syncPending(): void {
    this.pending.set(this.queue.length + this.decoding);
  }

  private finishIfIdle(): void {
    if (this.source === null && this.gapTimer === null && this.queue.length === 0 && this.decoding === 0) this.idleHandler?.();
  }

  private endSource(): void {
    if (this.source === null) return;
    const source = this.source;
    this.source = null;
    this.playingPiece = null;
    source.onended = null;
    try {
      source.stop();
    } catch {
      source.disconnect();
    }
    source.disconnect();
  }

  private clearGap(): void {
    if (this.gapTimer !== null) clearTimeout(this.gapTimer);
    this.gapTimer = null;
  }
}
