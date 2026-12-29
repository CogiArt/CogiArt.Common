// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says that the page is a protected window in the middle of its step, and in which words the step is named. While it is held, the
 * step's own request is marked so that the server asks for the own proof even where the route alone would not: a protected window
 * changes nothing and shows nothing of the log without password and code. It is one request: once that has succeeded, what follows it
 * is not marked.
 * @param method - The method of the step's request
 * @param path - A part of its address, where the method alone does not say which request it is
 */
import { Injectable } from '@angular/core';
import { KcOwnProofAction } from './kc-own-proof-action.interface';
import { KcWindowStepHold } from './kc-window-step-hold.interface';

@Injectable({ providedIn: 'root' })
export class KcWindowStep {
  private held: KcWindowStepHold | null = null;

  hold(action: KcOwnProofAction, method: KcWindowStepHold['method'], path = ''): void {
    this.held = { action, method, path };
  }

  release(): void {
    this.held = null;
  }

  current(): KcWindowStepHold | null {
    return this.held;
  }
}
