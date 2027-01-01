// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says whether a conversation mode runs, so that the other users of the microphone keep their hands off it: while it runs
 * nothing listens for a speech interruption, a recording the person starts ends the mode first, and a bar that is no longer on the
 * screen ends it as a folded one does.
 * @param ender - Ends the running mode; null when none runs
 * @param leaver - Ends it because its bar is gone
 */
import { computed, Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class SpeechConversationFlagService {
  private readonly ender = signal<(() => void) | null>(null);

  private leaver: (() => void) | null = null;

  readonly active = computed(() => this.ender() !== null);

  begin(ender: () => void, leaver?: () => void): void {
    this.end();
    this.ender.set(ender);
    this.leaver = leaver ?? null;
  }

  clear(ender: () => void): void {
    if (this.ender() !== ender) return;
    this.ender.set(null);
    this.leaver = null;
  }

  end(): void {
    this.ender()?.();
  }

  leave(): void {
    this.leaver?.();
  }
}
