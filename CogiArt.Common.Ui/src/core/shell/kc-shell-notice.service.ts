// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the client shell could not do, for a page without a toast (the chat panel): the panel frame shows it. It is dropped once the
 * page is hidden (Escape, folding, a role switch), so it never greets the owner the next time.
 * @param text - The i18n key to show, or null
 */
import { DOCUMENT } from '@angular/common';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class KcShellNoticeService {
  private readonly document = inject(DOCUMENT);

  readonly text = signal<string | null>(null);

  constructor() {
    const forget = (): void => {
      if (this.document.visibilityState === 'hidden') this.text.set(null);
    };
    this.document.addEventListener('visibilitychange', forget);
    inject(DestroyRef).onDestroy(() => this.document.removeEventListener('visibilitychange', forget));
  }
}
