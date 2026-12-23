// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Marks a navigation that does not leave the page (a shell signal, a link into an app), so that the window does not ask about
 * unsaved input for it. An app uses it for reserved addresses of the shell that it loads itself.
 * @param run - Runs the navigation
 * @param consume - True once if the window asks because of such a navigation
 */
import { Injectable } from '@angular/core';
import { KC_KEEP_PAGE_MS } from './kc-keep-page.constants';

@Injectable({ providedIn: 'root' })
export class KcKeepPageService {
  private keeping: ReturnType<typeof setTimeout> | null = null;

  run(navigate: () => void): void {
    this.consume();
    this.keeping = setTimeout(() => (this.keeping = null), KC_KEEP_PAGE_MS);
    navigate();
  }

  consume(): boolean {
    if (this.keeping === null) return false;
    clearTimeout(this.keeping);
    this.keeping = null;
    return true;
  }
}
