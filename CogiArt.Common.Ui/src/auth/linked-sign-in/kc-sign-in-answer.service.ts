// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answering side of the shared sign-in (only the app that signs in for the others). The app calls start once in its bar and its
 * text window. Only messages of a client shell that says signIn are answered, and each number only once per document. A silent
 * request is answered at once; a visible one waits, with pending true, until the person is signed in: the app shows its sign-in and
 * calls signedIn (after a reload the shell simply posts the request again). A request for a proof is never approved here: a silent
 * one is refused, a visible one goes to the house page, which answers it. Request and release are never stored or logged.
 * @param pending - A visible request waits for the person to sign in
 * @param start - Begin to answer the shell; hidden for the page that shows nothing, which takes no request for a proof
 * @param signedIn - The person signed in without a new document
 * @param sessionUses - Grows with every own sign-in of the person
 * @param drop - A sign-out: the running approve call is aborted, nothing of an earlier request is answered any more
 */
import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom, Subject, takeUntil } from 'rxjs';
import { HttpStatus, KcShellBridgeService, KcShellMessage, KcShellMessageType, KcShellSignInMode, KcShellSignInStatus, statusOf } from '../../core';
import { KC_SHELL_REF_PARAM, KC_SHELL_SIGN_IN_RESULT_PATH, KC_SHELL_STATUS_PARAM } from '../../core/shell/kc-shell-bridge.constants';
import { isSignInRelease } from '../../core/shell/kc-shell-sign-in-value.helper';
import { kcHouseRequestOf } from '../../house-way/kc-house-fragment.helper';
import { parseKcHouseOrigin } from '../../house-way/kc-house-origin.helper';
import { KcHouseWayService } from '../../house-way/kc-house-way.service';
import { KC_HOUSE_PAGE_PATH } from '../../house-way/kc-house.constants';
import { DataLinkedSignInService } from './data-linked-sign-in.service';
import { KcSignInApproval } from './kc-sign-in-approval.interface';

type SignInRequestMessage = Extract<KcShellMessage, { type: 'sign-in-request' }>;

@Injectable({ providedIn: 'root' })
export class KcSignInAnswerService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly api = inject(DataLinkedSignInService);
  private readonly house = inject(KcHouseWayService);
  private readonly router = inject(Router);
  private readonly waiting = signal<SignInRequestMessage | null>(null);
  private readonly taken = new Set<string>();
  private readonly aborted = new Subject<void>();
  private active = false;
  private hidden = false;
  private generation = 0;
  private signIns = 0;

  readonly pending = computed(() => this.waiting() !== null);

  constructor() {
    this.bridge.onMessage((message) => this.receive(message));
  }

  start(hidden = false): void {
    if (!this.bridge.passesSignIn()) return;
    this.active = true;
    this.hidden = hidden;
    this.bridge.start();
  }

  sessionUses(): number {
    return this.signIns;
  }

  signedIn(): void {
    this.signIns++;
    const request = this.waiting();
    if (request === null) return;
    this.waiting.set(null);
    void this.approve(request);
  }

  drop(): void {
    this.generation++;
    this.aborted.next();
    this.waiting.set(null);
    this.house.withdraw();
  }

  private receive(message: KcShellMessage): void {
    if (message.type === KcShellMessageType.SIGNED_OUT) this.drop();
    if (message.type !== KcShellMessageType.SIGN_IN_REQUEST || !this.active || this.taken.has(message.ref)) return;
    this.taken.add(message.ref);
    if (kcHouseRequestOf(message.request)?.kind === 'fresh') {
      this.handOverProof(message);
      return;
    }
    if (message.mode === KcShellSignInMode.VISIBLE) this.waiting.set(null);
    void this.approve(message);
  }

  private handOverProof({ ref, mode, request, origin }: SignInRequestMessage): void {
    const asking = parseKcHouseOrigin(origin);
    const answer = (release: string | null): void => {
      if (release === null) this.reply(ref, KcShellSignInStatus.REFUSED);
      else this.reply(ref, KcShellSignInStatus.DONE, release);
    };
    if (!this.hidden && mode === KcShellSignInMode.VISIBLE && asking !== null && this.house.handOver(request, asking, answer)) {
      void this.router.navigateByUrl(KC_HOUSE_PAGE_PATH);
    } else {
      answer(null);
    }
  }

  private async approve(message: SignInRequestMessage): Promise<void> {
    const signInsBefore = this.signIns;
    const generation = this.generation;
    const approval = await this.ask(message, message.mode === KcShellSignInMode.SILENT);
    if (generation !== this.generation) return;
    if (approval.status === KcShellSignInStatus.DONE && isSignInRelease(approval.release)) {
      this.reply(message.ref, KcShellSignInStatus.DONE, approval.release);
    } else if (approval.status !== KcShellSignInStatus.SIGNED_OUT) {
      this.reply(message.ref, KcShellSignInStatus.REFUSED);
    } else if (message.mode === KcShellSignInMode.SILENT) {
      this.reply(message.ref, KcShellSignInStatus.SIGNED_OUT);
    } else if (signInsBefore !== this.signIns) {
      await this.approve(message);
    } else {
      this.waiting.set(message);
    }
  }

  private async ask({ request, origin }: SignInRequestMessage, background: boolean): Promise<KcSignInApproval> {
    try {
      return await firstValueFrom(this.api.approve(request, background, parseKcHouseOrigin(origin)).pipe(takeUntil(this.aborted)));
    } catch (error) {
      const signedOut = statusOf(error) === HttpStatus.UNAUTHORIZED;
      return { status: signedOut ? KcShellSignInStatus.SIGNED_OUT : KcShellSignInStatus.REFUSED };
    }
  }

  private reply(ref: string, status: string, release?: string): void {
    const fragment = release === undefined ? '' : `#${release}`;
    this.bridge.signal(`${KC_SHELL_SIGN_IN_RESULT_PATH}?${KC_SHELL_REF_PARAM}=${encodeURIComponent(ref)}&${KC_SHELL_STATUS_PARAM}=${status}${fragment}`);
  }
}
