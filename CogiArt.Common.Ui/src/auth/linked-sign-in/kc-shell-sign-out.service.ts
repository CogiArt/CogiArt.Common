// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Signing out, for all apps in the client shell. The app calls start once in its bar and its text window and uses signOut for its
 * own sign-out button. A sign-out wins over a running sign-in: its HTTP call is aborted and nothing of it is taken or answered,
 * then the session is ended and only then reported. The shell's signed-out (also in the app that signed out, also without a session) ends the session here and
 * confirms it at once, without reporting another sign-out. After either sign-out a page that holds unsaved input is not
 * replaced: holding stays true, the notice says so, and the app's own 401 handling must leave the page alone until release.
 * Secret values (kcForgetOnSessionEnd) leave the page first, with the click, so they never hold it; once more when the session has ended
 * or the server stayed silent. On signed-out the retries drop nothing until the session has ended: what was typed since then stays.
 * Other windows of an app that names a channel (KcSignOutWindowsService) hear of both moments. A window that only hears of the end ends,
 * reports and passes on nothing: it shows the app as signed out, or holds its unsaved input like after a sign-out of its own.
 * It asks for no silent sign-in either, for the client may not have taken the sign-out: until the client's signed-out or a sign-in.
 * The app is shown as signed out only a moment after the signal, because a reload or a new document in the same task would
 * swallow the signal and the source would stay signed in. When the own server cannot be reached on signed-out, the session is
 * ended again after short pauses, a few times; a new sign-in of the person or a new message ends those retries.
 * A server that does not answer in time counts as not reached, but its request stays on its way and may still end the session:
 * the app then neither counts as signed in nor asks for a silent sign-in until the person signs in. An answer after that is not heard.
 * @param start - The app's session: endSession completes when the server ended it (a 401 means there was none), showSignedOut
 *   shows the app as signed out; returns the function that removes it
 * @param signOut - The person signs out here; false when the server could not be reached: the session may or may not be there
 * @param holding - The page shows unsaved input and must be left alone: from the sign-out on, before the server has answered
 * @param keptSignedOut - The same, once the session has ended: only then may the person read that they are signed out
 * @param release - The person has seen the notice: show the app as signed out
 */
import { computed, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { defaultIfEmpty, firstValueFrom, map } from 'rxjs';
import { HttpStatus, KcSessionEndService, KcShellBridgeService, KcShellMessageType, KcUnsavedInputService, statusOf } from '../../core';
import { KC_SHELL_DONE_PARAM, KC_SHELL_SIGNED_OUT_PATH } from '../../core/shell/kc-shell-bridge.constants';
import { KC_SECTIONS_CONFIG } from '../../frame/app-sections/kc-sections-config.token';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KC_SHOW_SIGNED_OUT_DELAY_MS, KC_SIGN_OUT_WAIT_MS, KC_SIGNED_OUT_RETRY_DELAYS_MS } from './kc-shell-sign-out.constants';
import { KcShellSignOutHost } from './kc-shell-sign-out-host.interface';
import { KcSignInAnswerService } from './kc-sign-in-answer.service';
import { KcSignOutWindowsService } from './kc-sign-out-windows.service';

type Ending = 'ended' | 'failed' | 'unanswered';

@Injectable({ providedIn: 'root' })
export class KcShellSignOutService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly linked = inject(KcLinkedSignInService);
  private readonly answering = inject(KcSignInAnswerService);
  private readonly unsaved = inject(KcUnsavedInputService);
  private readonly sections = inject(KC_SECTIONS_CONFIG);
  private readonly sessionEnd = inject(KcSessionEndService);
  private readonly windows = inject(KcSignOutWindowsService);
  private readonly held = signal(false);
  private readonly over = signal(false);
  private host: KcShellSignOutHost | null = null;
  private early: string | null = null;
  private elsewhere = false;
  private endings = 0;
  private round = 0;
  private retry: ReturnType<typeof setTimeout> | null = null;

  readonly holding = this.held.asReadonly();
  readonly keptSignedOut = computed(() => this.held() && this.over());

  constructor() {
    this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.SIGNED_OUT) void this.follow(message.ref);
    });
    this.windows.ended.pipe(takeUntilDestroyed()).subscribe(() => this.endedElsewhere());
  }

  start(host: KcShellSignOutHost): () => void {
    this.host = host;
    this.windows.shownByHost = true;
    if (host.windows) this.windows.open(host.windows);
    if (this.bridge.passesSignIn()) this.bridge.start();
    const early = this.early;
    this.early = null;
    if (early !== null) void this.follow(early);
    return () => {
      if (this.host !== host) return;
      this.host = null;
      this.windows.shownByHost = false;
    };
  }

  async signOut(): Promise<boolean> {
    const host = this.host;
    if (host === null) return false;
    this.stopRetrying();
    this.abortSignIns();
    this.leave();
    this.holdUnsaved();
    const ending = await this.end(host);
    if (ending === 'unanswered') this.sessionEnd.leave();
    if (ending !== 'ended') {
      this.held.set(false);
      if (ending === 'failed') this.linked.signedIn();
      return false;
    }
    if (this.bridge.passesSignIn()) this.bridge.signal(KC_SHELL_SIGNED_OUT_PATH);
    if (!this.held()) this.show(host);
    return true;
  }

  release(): void {
    if (!this.held()) return;
    this.held.set(false);
    if (this.endings === 0 && this.host !== null) this.show(this.host);
  }

  private async follow(ref: string): Promise<void> {
    if (!this.bridge.passesSignIn()) return;
    this.stopRetrying();
    this.abortSignIns();
    const host = this.host;
    if (host === null) {
      this.early = ref;
      return;
    }
    await this.confirm(host, ref, this.round, this.sessionUses(), 0);
  }

  private async confirm(host: KcShellSignOutHost, ref: string, round: number, uses: number, retries: number): Promise<void> {
    if (retries === 0) this.leave();
    this.holdUnsaved();
    if ((await this.end(host)) !== 'ended') {
      this.held.set(false);
      if (round === this.round) this.retryLater(ref, round, uses, retries);
      return;
    }
    this.bridge.signal(`${KC_SHELL_SIGNED_OUT_PATH}?${KC_SHELL_DONE_PARAM}=${encodeURIComponent(ref)}`);
    if (!this.held()) this.show(host);
  }

  private retryLater(ref: string, round: number, uses: number, retries: number): void {
    const delay = KC_SIGNED_OUT_RETRY_DELAYS_MS[retries];
    if (delay === undefined) return;
    this.retry = setTimeout(() => {
      const host = this.host;
      if (host === null || uses !== this.sessionUses()) return;
      this.abortSignIns();
      void this.confirm(host, ref, round, uses, retries + 1);
    }, delay);
  }

  private stopRetrying(): void {
    this.round++;
    if (this.retry !== null) clearTimeout(this.retry);
    this.retry = null;
  }

  private sessionUses(): number {
    return this.linked.sessionUses() + this.answering.sessionUses();
  }

  private show(host: KcShellSignOutHost): void {
    const elsewhere = this.elsewhere;
    if (this.bridge.passesSignIn()) setTimeout(() => host.showSignedOut(elsewhere), KC_SHOW_SIGNED_OUT_DELAY_MS);
    else host.showSignedOut(elsewhere);
  }

  private abortSignIns(): void {
    this.linked.signOutStarted();
    this.answering.drop();
  }

  private async end(host: KcShellSignOutHost): Promise<Ending> {
    this.endings++;
    const ending = await this.ended(host);
    if (--this.endings === 0) this.linked.signOutEnded(ending !== 'unanswered');
    if (ending === 'ended') {
      this.sessionEnd.leave();
      this.over.set(true);
      this.elsewhere = false;
      this.windows.sayEnded();
    }
    return ending;
  }

  private leave(): void {
    this.sessionEnd.leave();
    this.windows.sayLeaving();
  }

  private endedElsewhere(): void {
    this.sessionEnd.leave();
    // The own sign-out that is still on its way shows the page itself, after its signal.
    if (this.host === null || this.endings > 0) return;
    this.abortSignIns();
    this.linked.signOutEnded(false);
    this.holdUnsaved();
    this.over.set(true);
    this.elsewhere = true;
    if (!this.held()) this.show(this.host);
  }

  private holdUnsaved(): void {
    if (this.held() || (this.unsaved.state() === null && this.sections.hasUnsavedInput?.() !== true)) return;
    this.over.set(false);
    this.held.set(true);
  }

  private async ended(host: KcShellSignOutHost): Promise<Ending> {
    let late: ReturnType<typeof setTimeout> | undefined;
    const unanswered = new Promise<Ending>((resolve) => (late = setTimeout(() => resolve('unanswered'), KC_SIGN_OUT_WAIT_MS)));
    try {
      const ended = firstValueFrom(host.endSession().pipe(map((): Ending => 'ended'), defaultIfEmpty<Ending, Ending>('ended')));
      return await Promise.race([ended, unanswered]);
    } catch (error) {
      return statusOf(error) === HttpStatus.UNAUTHORIZED ? 'ended' : 'failed';
    } finally {
      clearTimeout(late);
    }
  }
}
