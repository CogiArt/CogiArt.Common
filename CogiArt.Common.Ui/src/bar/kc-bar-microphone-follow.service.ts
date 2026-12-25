// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The microphone that follows a switch between the apps of a client shell (contract 2 section 10), for the bar window only.
 * It tells a shell that announces followsMicrophone whether the microphone of this bar is on, only when that changes, after
 * the page said that it listens and in a task of its own. It keeps the request of the shell to switch the microphone on until
 * the bar can do what a click would do, for no longer than the shell allows; a fold, hiding the window and a click on the
 * microphone drop it.
 * @param pending - A request waits and the window is shown
 * @param on - The microphone of this bar is on by the person's choice
 */
import { DOCUMENT } from '@angular/common';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { KcShellBridgeService, KcShellMessageType } from '../core';

const VISIBILITY_EVENT = 'visibilitychange';
const HIDDEN_STATE: DocumentVisibilityState = 'hidden';

@Injectable({ providedIn: 'root' })
export class KcBarMicrophoneFollowService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly document = inject(DOCUMENT);
  private readonly deadline = signal<number | null>(null);
  private readonly shown = signal(this.document.visibilityState !== HIDDEN_STATE);
  private on = false;
  private reported = false;
  private reporting = false;

  readonly pending = computed(() => this.deadline() !== null && this.shown());

  constructor() {
    const onVisibilityChange = (): void => {
      const shown = this.document.visibilityState !== HIDDEN_STATE;
      this.shown.set(shown);
      if (!shown) this.drop();
    };
    this.document.addEventListener(VISIBILITY_EVENT, onVisibilityChange);
    const leave = this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.FOLDED) this.drop();
      else if (message.type === KcShellMessageType.MICROPHONE && this.bridge.isBar()) this.deadline.set(Date.now() + message.withinMs);
    });
    inject(DestroyRef).onDestroy(() => {
      this.document.removeEventListener(VISIBILITY_EVENT, onVisibilityChange);
      leave();
    });
  }

  report(on: boolean): void {
    this.on = on;
    if (this.reporting || on === this.reported || !this.bridge.followsMicrophone() || !this.bridge.isBar()) return;
    this.reporting = true;
    this.bridge.afterListen(() => {
      this.reporting = false;
      if (this.on === this.reported) return;
      this.reported = this.on;
      this.bridge.reportMicrophone(this.on);
    });
  }

  /** Takes the waiting request; false when none waits or its time is up. */
  claim(): boolean {
    const deadline = this.deadline();
    this.drop();
    return deadline !== null && Date.now() <= deadline;
  }

  drop(): void {
    this.deadline.set(null);
  }
}
