// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lets the cards of an app ask a linked source for news without knowing whether the app has one. An app with a linked source
 * registers the check (KcLinkedWatchService); everywhere else a request does nothing. Requests closer than 15 s are dropped.
 * @param revision - Counts the finished checks; cards showing shared values reload when it moves
 */
import { Injectable, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_LINKED_REFRESH_BRAKE_MS } from './kc-linked-refresh.constants';

@Injectable({ providedIn: 'root' })
export class KcLinkedRefreshService {
  private readonly checks = signal(0);
  private check: (() => Observable<unknown>) | null = null;
  private last = Number.NEGATIVE_INFINITY;

  readonly revision = this.checks.asReadonly();

  register(check: () => Observable<unknown>): void {
    this.check = check;
  }

  request(): void {
    if (this.check === null || Date.now() - this.last < KC_LINKED_REFRESH_BRAKE_MS) {
      return;
    }
    this.last = Date.now();
    this.check().subscribe({ next: () => this.checks.update((count) => count + 1), error: () => undefined });
  }
}
