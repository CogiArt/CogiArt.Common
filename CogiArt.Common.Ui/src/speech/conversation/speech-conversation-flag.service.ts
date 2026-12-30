// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says whether a conversation mode runs, so that the other users of the microphone keep their hands off it: while it runs
 * nothing listens for a speech interruption, and a recording the person starts ends the mode first.
 * @param ender - Ends the running mode; null when none runs
 */
import { computed, Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class SpeechConversationFlagService {
  private readonly ender = signal<(() => void) | null>(null);

  readonly active = computed(() => this.ender() !== null);

  begin(ender: () => void): void {
    this.end();
    this.ender.set(ender);
  }

  clear(ender: () => void): void {
    if (this.ender() === ender) this.ender.set(null);
  }

  end(): void {
    this.ender()?.();
  }
}
