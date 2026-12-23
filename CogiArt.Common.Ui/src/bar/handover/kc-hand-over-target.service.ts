// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Takes text another app's bar hands over: it asks the app whether it can take it, answers the client shell at once and changes
 * nothing until the shell commits the same id; without a commit within five seconds the text is discarded. A page that is handing
 * over itself answers busy, and a page without a receiver answers not-ready.
 * @param receiver - The app's check and commit; registering also starts listening to the shell,
 * so only the bar window registers one (the main window listens through KcSectionJumpService, which handles the shell's open)
 * @returns A function that removes the receiver and discards an uncommitted text
 */
import { inject, Injectable } from '@angular/core';
import { KcShellBridgeService, KcShellHandOverStatus, KcShellMessage, KcShellMessageType } from '../../core';
import { KcShellAppearanceService } from '../../appearance/kc-shell-appearance.service';
import { runsText } from '../provenance/kc-bar-run-text.helper';
import {
  KC_HANDOVER_COMMIT_TIMEOUT_MS,
  KC_HANDOVER_ID_PARAM,
  KC_HANDOVER_REASON_PARAM,
  KC_HANDOVER_RESULT_PATH,
  KC_HANDOVER_STATUS_PARAM,
} from './kc-hand-over.constants';
import { KcHandOverReasons } from './kc-hand-over-reason.constants';
import { KcHandOverReceiver } from './kc-hand-over-receiver.interface';
import { KcHandOverRefusal } from './kc-hand-over-refusal.type';
import { KcHandOver } from './kc-hand-over.interface';
import { KcHandOverService } from './kc-hand-over.service';

@Injectable({ providedIn: 'root' })
export class KcHandOverTargetService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly source = inject(KcHandOverService);
  private readonly appearance = inject(KcShellAppearanceService);
  private receiver: KcHandOverReceiver | null = null;
  private waiting: KcHandOver | null = null;
  private timer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    this.bridge.onMessage((message) => this.receive(message));
  }

  register(receiver: KcHandOverReceiver): () => void {
    this.receiver = receiver;
    this.bridge.start();
    return () => {
      if (this.receiver !== receiver) return;
      this.receiver = null;
      this.discard();
    };
  }

  private receive(message: KcShellMessage): void {
    if (message.type === KcShellMessageType.HANDOVER) {
      const { id, from, mode, runs, provenOnThisPc } = message;
      this.offer({ id, from, mode, runs, text: runsText(runs), provenOnThisPc });
    } else if (message.type === KcShellMessageType.HANDOVER_COMMIT && this.waiting?.id === message.id) {
      const handOver = this.waiting;
      this.discard();
      this.receiver?.commit(handOver);
    }
  }

  private offer(handOver: KcHandOver): void {
    if (this.waiting?.id === handOver.id) return;
    this.discard();
    const refusal = this.refusalOf(handOver);
    const answer = [
      [KC_HANDOVER_ID_PARAM, handOver.id],
      [KC_HANDOVER_STATUS_PARAM, refusal === null ? KcShellHandOverStatus.TAKEN : KcShellHandOverStatus.REFUSED],
      ...(refusal === null ? [] : [[KC_HANDOVER_REASON_PARAM, refusal]]),
    ]
      .map(([name, value]) => `${name}=${encodeURIComponent(value)}`)
      .join('&');
    if (refusal === null) {
      this.waiting = handOver;
      this.timer = setTimeout(() => this.discard(), KC_HANDOVER_COMMIT_TIMEOUT_MS);
    }
    this.bridge.navigate(`${KC_HANDOVER_RESULT_PATH}?${answer}`);
  }

  private refusalOf(handOver: KcHandOver): KcHandOverRefusal | null {
    if (this.source.pending()) return KcHandOverReasons.BUSY;
    if (this.receiver === null) return KcHandOverReasons.NOT_READY;
    try {
      return this.receiver.check(handOver);
    } catch {
      return KcHandOverReasons.NOT_READY;
    }
  }

  private discard(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
    this.waiting = null;
  }
}
