// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Headless voice of the app, one for the whole app (root), so the voice card, the app's bar, its message speakers and the speakers
 * of its explanations share one voice and one stop. It reads the app's answers aloud sentence by sentence while they stream in: the
 * app forwards the events of its answers to answer; each piece of text is cut into sentences (the app's token prefixes,
 * KC_SPOKEN_TOKEN_PREFIXES, keep a token and its digits together), each sentence goes to the speech route once (one request in flight,
 * no retry, and only while no decoded piece waits, so the voice service is never flooded) and the audio goes to the playback queue.
 * It speaks answers only when the voice is ready and the switch for spoken replies is on, and only for answers whose question was
 * prepared: prepare must be called synchronously in the click or key handler that sends a question; it ends old speech and opens the
 * audio (the autoplay policy of the browser). stop ends everything at once and drops a synthesis that answers later. A failed
 * synthesis stops the speech and leaves a translated failure text, never a text from the server; a busy voice is never asked again
 * by itself. Starting a question, the language change, the end of the answer and any failure release the audio. sample speaks one
 * fixed sentence the same way and needs only a ready voice (the sample button of the voice card); it needs the same click-handler
 * rule as prepare. read speaks one text of the app under a key (a greeting, an explanation, a line of a thread) with the same
 * click-handler rule: with needsSpokenReplies it needs the switch for spoken replies as well as a ready voice, with
 * endsWhenAnswerBegins it ends when an answer begins without a prepared question; it ends any other speech first, so one text
 * speaks at a time, and it is not an answer. toggleRead stops the text when the same key is read, else reads it (the behaviour of a
 * speaker button). readAutomatically reads a text without a click, for the case that the browser has allowed it: it needs the voice
 * ready and the switch on and then waits until the audio really runs; when the browser keeps the audio closed it gives up at once
 * and the text stays text. append adds words behind a text that is read or an answer that was handed over to its end, also while
 * readAutomatically still waits for the audio; it returns false and adds nothing when nothing speaks, during a sample and while
 * an answer still streams in. Whatever ends the speech drops the added words with it. whenHeard, asked right after words were handed
 * over (also while readAutomatically still waits for the audio), says how all words handed over so far ended: played only when each of
 * their sentences ran to its end, unheard when nothing was handed over, the audio stayed closed or one sentence brought no sound, stopped
 * when stop ended them; words added later do not change it. Of an answer that still streams in it covers the whole sentences so far.
 * It stays open only while the words are still on their way or the system interrupts a sentence that already ran (a call).
 * When the audio does not run within AUDIO_START_LIMIT_MS after the first piece was started, everything stops like stop, so nothing
 * starts late at some later click.
 * When a question is prepared with spoken replies switched on while the speech models are still being
 * installed (or will be tried again), the answer stays text, the failure text is the calm hint about the models instead, and the
 * state of the voice is asked again, so the next question speaks once the models are there. When a question is prepared with spoken
 * replies switched on while the voice cannot speak for another reason (voice model not installed, service not
 * answering or refusing, no local speech service), the answer stays text and the failure text is a quiet hint naming the reason,
 * once per session (the life of the app), never on every question and gone with the next one, and only to a person who works with
 * speech in this session: used the microphone, switched spoken replies on themselves (SpeechUseService) or had a voice that was ready; a state that could not be read gives no hint. setMuted switches the stored spoken
 * replies (the same switch as the voice card; it belongs to this device, also while the other settings come from a linked app), stops the voice at once when it
 * mutes, then asks the voice state again and tells the speech cards (SpeechSettingsRevisionService); it returns whether it worked,
 * the i18n key of the refusal, or that the session ended. refreshQuietly asks the voice state again without the loading state and keeps
 * the last state when the question fails (the voice card asks so while the speech models are being installed). Inside the desktop shell
 * (KcShellHostService.isHosted()) nothing is read in a hidden window (a folded bar is hidden): hiding the document stops everything
 * like stop, and while it is hidden prepare opens no audio and sample, read and readAutomatically do nothing. An answer stopped or
 * prepared like this stays silent to its end, also after the window is visible again; the next prepared question speaks. In a
 * browser or on a phone hiding the document changes nothing: an answer or a briefing keeps playing while the screen is locked or
 * another tab is in front, and new speech starts as when visible.
 * When the client shell reports that the bar was folded, everything stops like stop.
 * @param status - What the voice route said last (ready, switch, voice); null before the first answer or when it failed
 * @param enabled - The voice is ready and the switch for spoken replies is on
 * @param muted - The state is known and the switch for spoken replies is off
 * @param refreshing - The state of the voice is being asked
 * @param speaking - A sentence is being synthesised, decoded or played
 * @param answering - Speaking an answer of the app, not the sample sentence and not a text of read
 * @param readingKey - The key of the text of read being read aloud; null while none is
 * @param failureKey - i18n key of why the last spoken reply failed; null when it did not
 * @param event - One event of an answer of the app
 * @param key - The app's key of a text that is read (e.g. the id of an explanation or of a line of a thread)
 * @param text - The text to speak
 * @param options - When a text of read may speak and when it ends
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, DOCUMENT, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { catchError, map, Observable, of, Subscription, tap } from 'rxjs';
import {
  HttpStatus,
  injectErrorHandledByApp,
  KC_SPOKEN_TOKEN_PREFIXES,
  KcShellBridgeService,
  KcShellHostService,
  KcShellMessageType,
  statusOf,
  UiLanguage,
  WriteResult,
} from '../../core';
import { KcPageHoldService } from '../../core';
import { SpeechUseService } from '../shared/speech-use.service';
import { LanguageService } from '../../language';
import { KcFrontService } from '../../frame/outside/kc-front.service';
import { SpeechPlaybackQueueService } from '../media/speech-playback-queue.service';
import { SpeechSettingsRevisionService } from '../settings/speech-settings-revision.service';
import { DataSpeechService } from '../shared/data-speech.service';
import { speechModelInstallKey } from '../shared/speech-model-install-key.helper';
import { speechSaveErrorKey } from '../shared/speech-save-error-key.helper';
import { SpeechAnswerEvent } from '../shared/speech-answer-event.type';
import { SpeechHeard } from '../shared/speech-heard.type';
import { SpeechReadOptions } from '../shared/speech-read-options.interface';
import { splitSentences } from '../shared/speech-sentence-splitter.helper';
import { synthesisErrorKey, synthesisFailureOf } from '../shared/synthesis-failure.helper';
import { voiceUnavailableKey } from '../shared/voice-unavailable-key.helper';
import { VoiceStatus } from '../shared/voice-status.interface';

const VISIBILITY_EVENT = 'visibilitychange';
const HIDDEN_STATE: DocumentVisibilityState = 'hidden';
const AUTOMATIC_READ: SpeechReadOptions = { needsSpokenReplies: true, endsWhenAnswerBegins: false };

@Injectable({ providedIn: 'root' })
export class SpeechOutputController {
  private readonly api = inject(DataSpeechService);
  private readonly queue = inject(SpeechPlaybackQueueService);
  private readonly language = inject(LanguageService);
  private readonly revision = inject(SpeechSettingsRevisionService);
  private readonly tokenPrefixes = inject(KC_SPOKEN_TOKEN_PREFIXES);
  private readonly handledByApp = injectErrorHandledByApp();
  private readonly document = inject(DOCUMENT);
  private readonly shellHost = inject(KcShellHostService);
  private readonly speechUse = inject(SpeechUseService);

  private readonly statusValue = signal<VoiceStatus | null>(null);
  private readonly failure = signal<string | null>(null);
  private readonly refreshingValue = signal(false);
  private readonly fetching = signal(false);
  private readonly sampling = signal(false);
  private readonly reading = signal<string | null>(null);
  private readOptions: SpeechReadOptions | null = null;
  private armed = false;
  /** What append added while readAutomatically still waits for the audio; null while it does not. */
  private startingWith: string[] | null = null;
  /** How many sentences of the text itself readAutomatically will hand over once the audio runs. */
  private startingSentences = 0;
  /** The sentences of the current speech are counted from 1 in the order they are spoken. */
  private taken = 0;
  private playedUpTo = 0;
  private firstUnheard = Infinity;
  private listeners: { readonly upTo: number; readonly tell: (heard: SpeechHeard) => void }[] = [];
  private generation = 0;
  private ended = false;
  private buffer = '';
  private waiting: string[] = [];
  private request: Subscription | null = null;
  private inFlightId = 0;
  private requestCounter = 0;
  private lastLanguage: UiLanguage | null = null;
  private statusRequest: Subscription | null = null;
  private unavailableHintGiven = false;

  readonly status = this.statusValue.asReadonly();
  readonly failureKey = this.failure.asReadonly();
  readonly refreshing = this.refreshingValue.asReadonly();
  readonly enabled = computed(() => this.statusValue()?.ready === true && this.statusValue()?.spokenReplies === true);
  readonly muted = computed(() => {
    const status = this.statusValue();
    return status !== null && !status.spokenReplies;
  });
  readonly speaking = computed(() => this.fetching() || this.queue.playing() || this.queue.pending() > 0);
  readonly answering = computed(() => this.speaking() && !this.sampling() && this.reading() === null);
  readonly readingKey = computed(() => (this.speaking() ? this.reading() : null));

  private readonly front = inject(KcFrontService).front;

  constructor() {
    effect(() => {
      if (!this.front()) untracked(() => this.stop());
    });
    const onVisibilityChange = (): void => {
      if (this.silencedByShell()) this.stop();
    };
    this.document.addEventListener(VISIBILITY_EVENT, onVisibilityChange);
    inject(DestroyRef).onDestroy(() => this.document.removeEventListener(VISIBILITY_EVENT, onVisibilityChange));
    const leaveShell = inject(KcShellBridgeService).onMessage((message) => {
      if (message.type === KcShellMessageType.FOLDED) this.stop();
    });
    inject(DestroyRef).onDestroy(leaveShell);
    inject(DestroyRef).onDestroy(inject(KcPageHoldService).hold(() => this.speaking()));
    this.queue.onIdle(() => this.releaseWhenDone());
    this.queue.onBlocked(() => this.stop());
    effect(() => {
      const language = this.language.language();
      untracked(() => {
        if (this.lastLanguage !== null && this.lastLanguage !== language) this.stop();
        this.lastLanguage = language;
      });
    });
    effect(() => {
      this.queue.pending();
      untracked(() => this.pump());
    });
  }

  refresh(): void {
    this.statusRequest?.unsubscribe();
    this.refreshingValue.set(true);
    this.statusRequest = this.api.voiceStatus().subscribe({
      next: (status) => {
        this.statusValue.set(status);
        this.noteStatus(status);
        this.refreshingValue.set(false);
      },
      error: () => {
        this.statusValue.set(null);
        this.refreshingValue.set(false);
      },
    });
  }

  refreshQuietly(): void {
    this.statusRequest?.unsubscribe();
    this.statusRequest = this.api.voiceStatus(true).subscribe({
      next: (status) => {
        this.statusValue.set(status);
        this.noteStatus(status);
      },
      error: () => undefined,
    });
  }

  sample(text: string): void {
    this.stop();
    this.failure.set(null);
    if (this.statusValue()?.ready !== true || this.silencedByShell() || !this.queue.prime()) return;
    this.sampling.set(true);
    this.armed = true;
    this.ended = true;
    this.waiting = [text.trim()];
    this.pump();
  }

  read(key: string, text: string, options: SpeechReadOptions): void {
    this.stop();
    this.failure.set(null);
    if (!this.mayRead(options) || !this.queue.prime()) return;
    this.beginRead(key, text, options);
  }

  toggleRead(key: string, text: string, options: SpeechReadOptions): void {
    if (this.readingKey() === key) {
      this.stop();
      return;
    }
    this.read(key, text, options);
  }

  async readAutomatically(key: string, text: string): Promise<boolean> {
    this.stop();
    this.failure.set(null);
    if (!this.mayRead(AUTOMATIC_READ)) return false;
    this.startingWith = [];
    this.startingSentences = this.sentencesOf(text).length;
    const run = this.generation;
    const running = await this.queue.primeRunning();
    if (run !== this.generation) return false;
    if (!running) {
      this.tellAll('unheard');
      this.stop();
      return false;
    }
    const added = this.startingWith;
    this.startingWith = null;
    return this.beginRead(key, text, AUTOMATIC_READ, added);
  }

  append(text: string): boolean {
    if (this.startingWith !== null) {
      this.startingWith.push(...this.sentencesOf(text));
      return true;
    }
    if (!this.armed || !this.ended || this.sampling() || !this.speaking()) return false;
    this.waiting.push(...this.sentencesOf(text));
    this.pump();
    return true;
  }

  whenHeard(): Promise<SpeechHeard> {
    const upTo = this.startingWith !== null ? this.startingSentences + this.startingWith.length : this.taken + this.waiting.length;
    if (upTo === 0 || this.firstUnheard <= upTo) return Promise.resolve('unheard');
    if (this.playedUpTo >= upTo) return Promise.resolve('played');
    return new Promise((tell) => this.listeners.push({ upTo, tell }));
  }

  prepare(): void {
    this.stop();
    this.failure.set(null);
    if (this.enabled()) {
      this.armed = !this.silencedByShell() && this.queue.prime();
      return;
    }
    const status = this.statusValue();
    if (status?.spokenReplies !== true) return;
    const installHint = speechModelInstallKey(status.reason);
    if (installHint !== null) {
      this.failure.set(installHint);
      this.refresh();
      return;
    }
    if (this.speechUse.used) this.giveUnavailableHintOnce(status.reason);
  }

  answer(event: SpeechAnswerEvent): void {
    if (event.kind === 'cancel') {
      this.stop();
      return;
    }
    if (event.kind === 'begin' && this.reading() !== null && this.readOptions?.endsWhenAnswerBegins === true) this.stop();
    if (!this.armed) return;
    if (event.kind === 'begin') {
      this.buffer = '';
      if (this.waiting.length > 0) this.tellAll('stopped');
      this.waiting = [];
      this.ended = false;
      return;
    }
    if (event.kind === 'text') this.buffer += event.text;
    this.takeSentences(event.kind === 'end');
    if (event.kind === 'end') this.ended = true;
    this.pump();
    this.releaseWhenDone();
  }

  setMuted(muted: boolean): Observable<WriteResult> {
    if (muted) this.stop();
    return this.api.setSpokenReplies(!muted).pipe(
      tap(() => {
        if (!muted) this.speechUse.note();
        this.refresh();
        this.revision.changed();
      }),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        if (this.handledByApp(error)) return of<WriteResult>({ errorKey: null, sessionEnded: false, handledByApp: true });
        const status = statusOf(error);
        return of<WriteResult>({
          errorKey: speechSaveErrorKey(status, error instanceof HttpErrorResponse ? error.error : null),
          sessionEnded: status === HttpStatus.UNAUTHORIZED,
        });
      }),
    );
  }

  stop(): void {
    this.generation++;
    this.tellAll('stopped');
    this.taken = 0;
    this.playedUpTo = 0;
    this.firstUnheard = Infinity;
    this.request?.unsubscribe();
    this.request = null;
    this.inFlightId = 0;
    this.fetching.set(false);
    this.waiting = [];
    this.buffer = '';
    this.ended = false;
    this.armed = false;
    this.startingWith = null;
    this.sampling.set(false);
    this.reading.set(null);
    this.readOptions = null;
    this.queue.stop();
  }

  private noteStatus(status: VoiceStatus): void {
    if (status.ready) this.speechUse.note();
  }

  private giveUnavailableHintOnce(reason: string | null): void {
    const hint = voiceUnavailableKey(reason);
    if (hint === null || this.unavailableHintGiven) return;
    this.unavailableHintGiven = true;
    this.failure.set(hint);
  }

  private silencedByShell(): boolean {
    return this.shellHost.isHosted() && this.document.visibilityState === HIDDEN_STATE;
  }

  private mayRead(options: SpeechReadOptions): boolean {
    if (this.silencedByShell()) return false;
    return options.needsSpokenReplies ? this.enabled() : this.statusValue()?.ready === true;
  }

  private beginRead(key: string, text: string, options: SpeechReadOptions, added: readonly string[] | null = null): boolean {
    const sentences = [...this.sentencesOf(text), ...(added ?? [])];
    if (sentences.length === 0) {
      this.stop();
      return false;
    }
    this.reading.set(key);
    this.readOptions = options;
    this.armed = true;
    this.ended = true;
    this.waiting = sentences;
    this.pump();
    return true;
  }

  private takeSentences(final: boolean): void {
    const split = splitSentences(this.buffer, final, this.tokenPrefixes);
    this.buffer = split.rest;
    this.waiting.push(...this.trimmed(split.sentences));
  }

  private sentencesOf(text: string): string[] {
    return this.trimmed(splitSentences(text, true, this.tokenPrefixes).sentences);
  }

  private trimmed(sentences: readonly string[]): string[] {
    return sentences.map((sentence) => sentence.trim()).filter((sentence) => sentence !== '');
  }

  private pump(): void {
    if (!this.armed || this.inFlightId !== 0 || this.queue.pending() > 0) return;
    const sentence = this.waiting.shift();
    if (sentence === undefined) return;
    const id = ++this.requestCounter;
    const number = ++this.taken;
    this.inFlightId = id;
    this.fetching.set(true);
    const request = this.api.synthesize(sentence, this.language.language()).subscribe({
      next: (wav) => this.onAudio(id, number, wav),
      error: (error: unknown) => this.onError(id, error),
    });
    if (this.inFlightId === id) this.request = request;
  }

  private onAudio(id: number, number: number, wav: ArrayBuffer | null): void {
    if (id !== this.inFlightId) return;
    this.inFlightId = 0;
    this.request = null;
    this.fetching.set(false);
    const run = this.generation;
    if (wav === null) this.noteHeard(number, 'unheard');
    else void this.queue.enqueue(wav, (heard) => run === this.generation && this.noteHeard(number, heard));
    this.pump();
    this.releaseWhenDone();
  }

  private noteHeard(number: number, heard: SpeechHeard): void {
    if (heard === 'stopped') this.tellAll('stopped');
    if (heard === 'played') this.playedUpTo = number;
    else this.firstUnheard = Math.min(this.firstUnheard, number);
    const settled = (upTo: number): SpeechHeard | null => (this.firstUnheard <= upTo ? 'unheard' : this.playedUpTo >= upTo ? 'played' : null);
    this.listeners = this.listeners.filter(({ upTo, tell }) => {
      const result = settled(upTo);
      if (result !== null) tell(result);
      return result === null;
    });
  }

  private tellAll(heard: SpeechHeard): void {
    const listeners = this.listeners;
    this.listeners = [];
    listeners.forEach(({ tell }) => tell(heard));
  }

  private onError(id: number, error: unknown): void {
    if (id !== this.inFlightId) return;
    const failure = this.handledByApp(error)
      ? null
      : synthesisFailureOf(statusOf(error), error instanceof HttpErrorResponse ? error.error : null);
    this.tellAll('unheard');
    this.stop();
    if (failure !== null) this.failure.set(synthesisErrorKey(failure));
  }

  private releaseWhenDone(): void {
    if (!this.armed || !this.ended) return;
    if (this.waiting.length > 0 || this.inFlightId !== 0 || this.queue.playing() || this.queue.pending() > 0) return;
    this.stop();
  }
}
