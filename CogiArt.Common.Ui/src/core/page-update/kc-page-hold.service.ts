// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What runs on a page and would be lost by loading it again, beyond what the page shows: a recording, a spoken or a running
 * answer. Whoever runs such a thing says so here; unlike KcUnsavedInputService this never makes a window ask before it closes.
 * @param holds - True while loading the page again would lose something
 * @param repeatable - It only reads or runs without the person, so the loaded page does it again: a page that loads itself still waits
 *   for it (held), but nobody is asked about it (working)
 */
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class KcPageHoldService {
  private readonly predicates = new Map<() => boolean, boolean>();

  /** Returns the function that takes the predicate back. */
  hold(holds: () => boolean, repeatable = false): () => void {
    this.predicates.set(holds, repeatable);
    return () => {
      this.predicates.delete(holds);
    };
  }

  held(): boolean {
    return [...this.predicates.keys()].some((holds) => holds());
  }

  working(): boolean {
    return [...this.predicates].some(([holds, repeatable]) => !repeatable && holds());
  }
}
