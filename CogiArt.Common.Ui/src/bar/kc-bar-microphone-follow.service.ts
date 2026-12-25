// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The microphone that follows a switch between the apps of a client shell (contract 2 section 10), for the bar window only.
 * It tells a shell that announces followsMicrophone whether the microphone of this bar is on or off, or that the bar offers none
 * any more: its first state and every change, after the page said that it listens and in a task of its own. It keeps the request
 * of the shell to switch the microphone on or off until the bar can do what a click would do, for no longer than the shell
 * allows; a fold, hiding the window and a click on the microphone drop it.
 * @param pending - The state a waiting request wants, while the window is shown; else null
 * @param state - The microphone of this bar by the person's choice; null while the bar offers none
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
  private readonly request = signal<{ readonly on: boolean; readonly deadline: number } | null>(null);
  private readonly shown = signal(this.document.visibilityState !== HIDDEN_STATE);
  private state: boolean | null = null;
  private reported: boolean | null = null;
  private reporting = false;

  readonly pending = computed(() => (this.shown() ? (this.request()?.on ?? null) : null));

  constructor() {
    const onVisibilityChange = (): void => {
      const shown = this.document.visibilityState !== HIDDEN_STATE;
      this.shown.set(shown);
      if (!shown) this.drop();
    };
    this.document.addEventListener(VISIBILITY_EVENT, onVisibilityChange);
    const leave = this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.FOLDED) this.drop();
      else if (message.type === KcShellMessageType.MICROPHONE && this.bridge.isBar()) this.request.set({ on: message.on, deadline: Date.now() + message.withinMs });
    });
    inject(DestroyRef).onDestroy(() => {
      this.document.removeEventListener(VISIBILITY_EVENT, onVisibilityChange);
      leave();
    });
  }

  report(state: boolean | null): void {
    this.state = state;
    if (this.reporting || state === this.reported || !this.bridge.followsMicrophone() || !this.bridge.isBar()) return;
    this.reporting = true;
    this.bridge.afterListen(() => {
      this.reporting = false;
      if (this.state === this.reported) return;
      this.reported = this.state;
      this.bridge.reportMicrophone(this.state);
    });
  }

  /** Takes the waiting request; false when none waits or its time is up. */
  claim(): boolean {
    const request = this.request();
    this.drop();
    return request !== null && Date.now() <= request.deadline;
  }

  drop(): void {
    this.request.set(null);
  }
}
