// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says that the page is a protected window in the middle of its step, and in which words the step is named. While it is held, the
 * requests of the page are marked so that the server asks for the own proof even where the route alone would not: a protected window
 * never changes anything without password and code.
 */
import { Injectable } from '@angular/core';
import { KcOwnProofAction } from './kc-own-proof-action.interface';

@Injectable({ providedIn: 'root' })
export class KcWindowStep {
  private held: KcOwnProofAction | null = null;

  hold(action: KcOwnProofAction): void {
    this.held = action;
  }

  release(): void {
    this.held = null;
  }

  current(): KcOwnProofAction | null {
    return this.held;
  }
}
