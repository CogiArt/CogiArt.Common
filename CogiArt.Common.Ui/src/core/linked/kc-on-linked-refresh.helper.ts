// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Called in the constructor of a card with shared values: asks for news as the card opens and reloads it after a check.
 * @param reload - Loads the card's values again
 */
import { effect, inject, untracked } from '@angular/core';
import { KcLinkedRefreshService } from './kc-linked-refresh.service';

export function kcOnLinkedRefresh(reload: () => void): void {
  const linked = inject(KcLinkedRefreshService);
  const seen = linked.revision();
  effect(() => {
    if (linked.revision() !== seen) {
      untracked(reload);
    }
  });
  linked.request();
}
