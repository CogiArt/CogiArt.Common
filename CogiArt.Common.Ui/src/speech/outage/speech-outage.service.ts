// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Collects why speech input and reading aloud do not work, so one message of the page can tell it once. The cards report their
 * reasons; while a message is on the page they only point to it.
 * @param shown - True while a message is on the page
 * @param input - i18n keys of the reasons speech input does not work; empty while it works
 * @param output - i18n keys of the reasons reading aloud does not work; empty while it works
 * @param source - Which of the two reports
 * @param reasons - i18n keys of its reasons
 */
import { computed, Injectable, signal } from '@angular/core';
import { SpeechOutageSource } from './speech-outage-source.type';

@Injectable({ providedIn: 'root' })
export class SpeechOutageService {
  private readonly messages = signal(0);
  private readonly inputReasons = signal<readonly string[]>([]);
  private readonly outputReasons = signal<readonly string[]>([]);

  readonly shown = computed(() => this.messages() > 0);
  readonly input = this.inputReasons.asReadonly();
  readonly output = this.outputReasons.asReadonly();

  attach(): () => void {
    this.messages.update((count) => count + 1);
    return () => this.messages.update((count) => count - 1);
  }

  report(source: SpeechOutageSource, reasons: readonly string[]): void {
    const target = source === 'input' ? this.inputReasons : this.outputReasons;
    target.set(reasons);
  }
}
