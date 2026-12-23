// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Signing out, for all apps in the client shell. The app calls start once in its bar and its text window and uses signOut for its
 * own sign-out button. A sign-out wins over a running sign-in: its HTTP call is aborted and nothing of it is taken or answered,
 * then the session is ended and only then reported. The shell's signed-out (also in the app that signed out, also without a session) ends the session here and
 * confirms it at once, without reporting another sign-out. After either sign-out a page that holds unsaved input is not
 * replaced: holding stays true, the notice says so, and the app's own 401 handling must leave the page alone until release.
 * @param start - The app's session: endSession completes when the server ended it (a 401 means there was none), showSignedOut
 *   shows the app as signed out; returns the function that removes it
 * @param signOut - The person signs out here; false when the server could not be reached and nothing changed
 * @param holding - Signed out, but the page still shows unsaved input
 * @param release - The person has seen the notice: show the app as signed out
 */
import { inject, Injectable, signal } from '@angular/core';
import { defaultIfEmpty, firstValueFrom } from 'rxjs';
import { HttpStatus, KcShellBridgeService, KcShellMessageType, KcUnsavedInputService, statusOf } from '../../core';
import { KC_SHELL_DONE_PARAM, KC_SHELL_SIGNED_OUT_PATH } from '../../core/shell/kc-shell-bridge.constants';
import { KC_SECTIONS_CONFIG } from '../../frame/app-sections/kc-sections-config.token';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KcShellSignOutHost } from './kc-shell-sign-out-host.interface';
import { KcSignInAnswerService } from './kc-sign-in-answer.service';

@Injectable({ providedIn: 'root' })
export class KcShellSignOutService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly linked = inject(KcLinkedSignInService);
  private readonly answering = inject(KcSignInAnswerService);
  private readonly unsaved = inject(KcUnsavedInputService);
  private readonly sections = inject(KC_SECTIONS_CONFIG);
  private readonly held = signal(false);
  private host: KcShellSignOutHost | null = null;
  private early: string | null = null;
  private endings = 0;

  readonly holding = this.held.asReadonly();

  constructor() {
    this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.SIGNED_OUT) void this.follow(message.ref);
    });
  }

  start(host: KcShellSignOutHost): () => void {
    this.host = host;
    if (this.bridge.passesSignIn()) this.bridge.start();
    const early = this.early;
    this.early = null;
    if (early !== null) void this.follow(early);
    return () => {
      if (this.host === host) this.host = null;
    };
  }

  async signOut(): Promise<boolean> {
    const host = this.host;
    if (host === null) return false;
    this.abortSignIns();
    this.holdUnsaved();
    if (!(await this.end(host))) {
      this.held.set(false);
      this.linked.signedIn();
      return false;
    }
    if (this.bridge.passesSignIn()) this.bridge.signal(KC_SHELL_SIGNED_OUT_PATH);
    if (!this.held()) host.showSignedOut();
    return true;
  }

  release(): void {
    if (!this.held()) return;
    this.held.set(false);
    this.host?.showSignedOut();
  }

  private async follow(ref: string): Promise<void> {
    if (!this.bridge.passesSignIn()) return;
    this.abortSignIns();
    const host = this.host;
    if (host === null) {
      this.early = ref;
      return;
    }
    this.holdUnsaved();
    if (!(await this.end(host))) {
      this.held.set(false);
      return;
    }
    this.bridge.signal(`${KC_SHELL_SIGNED_OUT_PATH}?${KC_SHELL_DONE_PARAM}=${encodeURIComponent(ref)}`);
    if (!this.held()) host.showSignedOut();
  }

  private abortSignIns(): void {
    this.linked.signOutStarted();
    this.answering.drop();
  }

  private async end(host: KcShellSignOutHost): Promise<boolean> {
    this.endings++;
    const ended = await this.ended(host);
    if (--this.endings === 0) this.linked.signOutEnded();
    return ended;
  }

  private holdUnsaved(): void {
    if (this.unsaved.state() !== null || this.sections.hasUnsavedInput?.() === true) this.held.set(true);
  }

  private async ended(host: KcShellSignOutHost): Promise<boolean> {
    try {
      await firstValueFrom(host.endSession().pipe(defaultIfEmpty(null)));
      return true;
    } catch (error) {
      return statusOf(error) === HttpStatus.UNAUTHORIZED;
    }
  }
}
