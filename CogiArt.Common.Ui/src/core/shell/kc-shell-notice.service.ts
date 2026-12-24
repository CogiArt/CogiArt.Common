// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the client shell could not do, for a page without a toast (the chat panel): the panel frame shows it.
 * @param text - The i18n key to show, or null
 */
import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class KcShellNoticeService {
  readonly text = signal<string | null>(null);
}
