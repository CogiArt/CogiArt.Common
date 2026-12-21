// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The demo's notifier for the library: it keeps the i18n key of the last error text, which the settings page shows.
 * @param message - The key of the last error text, or null while there was none
 */
import { Injectable, signal } from '@angular/core';
import { KcNotifier } from '@cogiart/common/core';

@Injectable({ providedIn: 'root' })
export class DemoNotifier implements KcNotifier {
  readonly message = signal<string | null>(null);

  error(textKey: string): void {
    this.message.set(textKey);
  }
}