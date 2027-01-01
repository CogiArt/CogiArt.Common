// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The asking side of the shared sign-in (bar and text window, never the chat panel). It takes part only when the client shell says
 * signIn: the app's server opens an attempt, the shell passes its request on, and the release value that comes back to this window
 * finishes it. One attempt runs at a time and callers share it. It never opens a second silent attempt by itself: open asks once
 * per document, afterUnauthorized once and then pauses (after a failure until a sign-in succeeded). The shell's signed-out aborts
 * a running attempt here too, whether or not the app has a sign-out service yet. Request and release are held
 * only while an attempt runs; after a sign-out on a page (KcKeptSignOutService) no document asks silently, only the button asks; every error is dropped here, so neither reaches a log or an error message.
 * @param phase - Where the sign-in stands
 * @param sourceName - The name of the app that signs in: the link's, else as the app's server or the shell names it, or null
 * @param loadSource - Asks the app's server for the source of the link (the sign-in page has no session)
 * @param useOwnPassword - The person chose the app's own password: the running attempt ends
 * @param open - The one silent attempt of a page without a session
 * @param retryQuietly - Another silent attempt that changes nothing unless it succeeds (window focus)
 * @param signIn - The person asked for it: the visible sign-in
 * @param afterUnauthorized - A 401 of the app's own calls; true when a session exists again
 * @param signedIn - The app's own sign-in succeeded
 * @param signOutStarted - A sign-out wins: the running attempt and its HTTP call are aborted, nothing starts until signOutEnded,
 *   and nothing is asked on load or after a 401 until the next sign-in (used by KcShellSignOutService)
 * @param sessionUses - Grows whenever a session may be opened (sign-in page, attempt, 401, own sign-in)
 * @param signOutEnded - The session was ended or could not be: the button and a quiet retry (focus) work again; the shell and the
 *   server refuse a silent attempt while the sign-out is pending. Without an answer, or for an end only heard of from
 *   another window (false), neither may know of it, so nothing is asked silently until the person signs in
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom, Subject, takeUntil } from 'rxjs';
import { HttpStatus, statusOf, KcLinkedSourceService, kcSourcePlace, KcShellBridgeService, KcShellMessage, KcShellMessageType, KcShellSignInMode, KcShellSignInModeName, KcShellSignInStatus } from '../../core';
import { KcKeptSignOutService } from '../../core/session/kc-kept-sign-out.service';
import { KC_SHELL_MODE_PARAM, KC_SHELL_SIGN_IN_PATH } from '../../core/shell/kc-shell-bridge.constants';
import { DataLinkedSignInService } from './data-linked-sign-in.service';
import { KC_SIGN_IN_SILENT_WAIT_MS, KC_SIGN_IN_UNAUTHORIZED_PAUSE_MS, KC_SIGN_IN_VISIBLE_WAIT_MS, KcSignInRefusal } from './kc-linked-sign-in.constants';
import { KcSignInPhase } from './kc-sign-in-phase.constants';
import { KcSignInPhaseName } from './kc-sign-in-phase.type';

type SignInResult = Extract<KcShellMessage, { type: 'sign-in-result' }>;

const NEEDS_PERSON_REASONS: ReadonlySet<string> = new Set(['not-front', 'busy', 'sign-out-pending']);
const TIMEOUT_REASON = 'timeout';
const UNAVAILABLE_REASON = 'unavailable';
const RETRY_PHASES: ReadonlySet<KcSignInPhaseName> = new Set([KcSignInPhase.NEEDS_PERSON, KcSignInPhase.OWN_SIGN_IN, KcSignInPhase.SOURCE_UNREACHABLE]);

@Injectable({ providedIn: 'root' })
export class KcLinkedSignInService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly api = inject(DataLinkedSignInService);
  private readonly linkedSource = inject(KcLinkedSourceService);
  private readonly kept = inject(KcKeptSignOutService);
  private readonly current = signal<KcSignInPhaseName>(KcSignInPhase.IDLE);
  private running: Promise<boolean> | null = null;
  private answer: ((result: SignInResult | null) => void) | null = null;
  private generation = 0;
  private readonly aborted = new Subject<void>();
  private muted = false;
  private ending = false;
  private unanswered = false;
  private pausedUntil = 0;
  private uses = 0;

  private readonly asked = signal<string | null | undefined>(undefined);

  readonly phase = this.current.asReadonly();
  private readonly overfull = signal(false);
  /** The last try was refused because too many sign-ins were open. */
  readonly tooMany = this.overfull.asReadonly();
  /** The source's name as the app's server says it; null without a link, undefined while unknown. */
  readonly connection = this.asked.asReadonly();
  readonly sourceName = computed(() => {
    const connected = this.linkedSource.source()?.name || this.asked() || null;
    return connected ?? kcSourcePlace(this.bridge.roles(), null, this.bridge.hasHouse())?.name ?? null;
  });

  constructor() {
    this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.SIGN_IN_RESULT) this.answer?.(message);
      if (message.type === KcShellMessageType.SIGNED_OUT) this.stop();
    });
  }

  loadSource(): void {
    this.api.sourceName().subscribe({
      next: (answer) => this.asked.set(answer.name),
      error: () => this.asked.set(undefined),
    });
  }

  useOwnPassword(): void {
    this.cancel();
    this.current.set(KcSignInPhase.OWN_CHOSEN);
  }

  takesPart(): boolean {
    return this.bridge.passesSignIn();
  }

  sessionUses(): number {
    return this.uses;
  }

  open(): Promise<boolean> {
    this.uses++;
    if (!this.takesPart()) return this.stay(KcSignInPhase.OWN_SIGN_IN);
    if (this.muted || this.ending || this.kept.stands()) return this.stay(KcSignInPhase.NEEDS_PERSON);
    if (this.running !== null) return this.running;
    const phase = this.current();
    if (phase === KcSignInPhase.IDLE) return this.run(KcShellSignInMode.SILENT);
    if (phase === KcSignInPhase.SIGNED_IN) this.current.set(KcSignInPhase.NEEDS_PERSON);
    return Promise.resolve(false);
  }

  retryQuietly(): Promise<boolean> {
    if (!this.takesPart() || this.ending || this.unanswered || this.kept.stands()) return Promise.resolve(false);
    if (this.running !== null) return this.running;
    const phase = this.current();
    if (!RETRY_PHASES.has(phase)) return Promise.resolve(false);
    return this.run(KcShellSignInMode.SILENT, true);
  }

  signIn(): Promise<boolean> {
    if (!this.takesPart() || this.ending) return Promise.resolve(false);
    this.muted = false;
    this.unanswered = false;
    this.kept.forget();
    return this.run(KcShellSignInMode.VISIBLE);
  }

  afterUnauthorized(): Promise<boolean> {
    this.uses++;
    if (!this.takesPart() || this.muted || this.ending || this.kept.stands()) return Promise.resolve(false);
    if (this.running !== null) return this.running;
    if (Date.now() < this.pausedUntil) return Promise.resolve(false);
    this.pausedUntil = Number.POSITIVE_INFINITY;
    return this.run(KcShellSignInMode.SILENT).then((signedIn) => {
      if (signedIn) this.pausedUntil = Date.now() + KC_SIGN_IN_UNAUTHORIZED_PAUSE_MS;
      return signedIn;
    });
  }

  signedIn(): void {
    this.uses++;
    this.cancel();
    this.muted = false;
    this.unanswered = false;
    this.pausedUntil = 0;
    this.current.set(KcSignInPhase.SIGNED_IN);
  }

  signOutStarted(): void {
    this.ending = true;
    this.stop();
  }

  signOutEnded(answered = true): void {
    this.ending = false;
    this.unanswered = !answered;
  }

  private stop(): void {
    this.muted = true;
    this.cancel();
    this.current.set(KcSignInPhase.NEEDS_PERSON);
  }

  private stay(phase: KcSignInPhaseName): Promise<boolean> {
    this.current.set(phase);
    return Promise.resolve(false);
  }

  private cancel(): void {
    this.generation++;
    this.aborted.next();
    this.answer?.(null);
    this.running = null;
  }

  private run(mode: KcShellSignInModeName, quiet = false): Promise<boolean> {
    this.uses++;
    this.cancel();
    const generation = this.generation;
    if (!quiet) this.current.set(mode === KcShellSignInMode.VISIBLE ? KcSignInPhase.WAITING : KcSignInPhase.OPENING);
    const done = this.attempt(mode, generation).then((phase) => this.settle(generation, phase, quiet));
    this.running = done;
    return done;
  }

  private settle(generation: number, phase: KcSignInPhaseName, quiet: boolean): boolean {
    if (generation !== this.generation) return false;
    this.running = null;
    const signedIn = phase === KcSignInPhase.SIGNED_IN;
    if (signedIn) this.pausedUntil = 0;
    if (signedIn || !quiet) this.current.set(phase);
    return signedIn;
  }

  private async attempt(mode: KcShellSignInModeName, generation: number): Promise<KcSignInPhaseName> {
    const stale = (): boolean => generation !== this.generation;
    const background = mode === KcShellSignInMode.SILENT;
    this.bridge.start();
    this.overfull.set(false);
    try {
      const started = await firstValueFrom(this.api.start(background).pipe(takeUntil(this.aborted)));
      if (stale()) return KcSignInPhase.NEEDS_PERSON;
      await this.listening();
      if (stale()) return KcSignInPhase.NEEDS_PERSON;
      const result = await this.ask(mode, started.request);
      if (stale()) return KcSignInPhase.NEEDS_PERSON;
      if (result === null || result.status !== KcShellSignInStatus.DONE) return this.without(mode, result);
      // Another window may have signed out meanwhile. A finish that is already on its way is undone by the server with the sign-out.
      if (background && this.kept.stands()) return KcSignInPhase.NEEDS_PERSON;
      await firstValueFrom(this.api.finish(started.attemptId, result.release, background).pipe(takeUntil(this.aborted)));
      return KcSignInPhase.SIGNED_IN;
    } catch (error) {
      return this.refused(mode, error);
    }
  }

  private refused(mode: KcShellSignInModeName, error: unknown): KcSignInPhaseName {
    const reason = statusOf(error) === HttpStatus.CONFLICT ? (error as HttpErrorResponse).error?.reason : null;
    this.overfull.set(reason === KcSignInRefusal.TOO_MANY);
    if (reason === KcSignInRefusal.SIGN_OUT_PENDING && mode === KcShellSignInMode.SILENT) return KcSignInPhase.NEEDS_PERSON;
    const unreachable = reason === KcSignInRefusal.SIGN_OUT_PENDING || reason === KcSignInRefusal.UNREACHABLE;
    return unreachable ? KcSignInPhase.SOURCE_UNREACHABLE : KcSignInPhase.OWN_SIGN_IN;
  }

  private listening(): Promise<void> {
    return new Promise((resolve) => this.bridge.afterListen(resolve));
  }

  private ask(mode: KcShellSignInModeName, request: string): Promise<SignInResult | null> {
    const wait = mode === KcShellSignInMode.VISIBLE ? KC_SIGN_IN_VISIBLE_WAIT_MS : KC_SIGN_IN_SILENT_WAIT_MS;
    return new Promise((resolve) => {
      const settle = (result: SignInResult | null): void => {
        clearTimeout(timer);
        this.answer = null;
        resolve(result);
      };
      const timer = setTimeout(() => settle(null), wait);
      this.answer = settle;
      this.bridge.signal(`${KC_SHELL_SIGN_IN_PATH}?${KC_SHELL_MODE_PARAM}=${mode}#${request}`);
    });
  }

  private without(mode: KcShellSignInModeName, result: Exclude<SignInResult, { status: 'done' }> | null): KcSignInPhaseName {
    if (result?.status === KcShellSignInStatus.SIGNED_OUT) return KcSignInPhase.NEEDS_PERSON;
    if (result?.status === KcShellSignInStatus.REFUSED) return KcSignInPhase.OWN_SIGN_IN;
    const reason = result === null ? TIMEOUT_REASON : 'reason' in result ? (result.reason ?? '') : '';
    if (reason === UNAVAILABLE_REASON && mode === KcShellSignInMode.VISIBLE) return KcSignInPhase.SOURCE_UNREACHABLE;
    const personCanHelp = NEEDS_PERSON_REASONS.has(reason) || (reason === TIMEOUT_REASON && mode === KcShellSignInMode.VISIBLE);
    return personCanHelp ? KcSignInPhase.NEEDS_PERSON : KcSignInPhase.OWN_SIGN_IN;
  }
}
