// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The title of the card that takes settings over from another app while that card is on screen, null in an app or on a page without
 * it: a text names the card only where it can be found. Readable without an injector, because the helpers that choose a text key are
 * plain functions. Only the card writes it.
 * @param titleKey - i18n key of the title the card shows
 */
import { signal } from '@angular/core';

const shown = signal<string | null>(null);

export const kcShownSourceCardTitleKey = shown.asReadonly();

export function setKcShownSourceCardTitleKey(titleKey: string | null): void {
  shown.set(titleKey);
}
