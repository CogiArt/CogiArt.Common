// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What runs on a page and would be lost by loading it again, beyond what the page shows: a recording, a spoken or a running
 * answer. Whoever runs such a thing says so here; unlike KcUnsavedInputService this never makes a window ask before it closes.
 * @param holds - True while loading the page again would lose something
 */
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class KcPageHoldService {
  private readonly predicates = new Set<() => boolean>();

  /** Returns the function that takes the predicate back. */
  hold(holds: () => boolean): () => void {
    this.predicates.add(holds);
    return () => {
      this.predicates.delete(holds);
    };
  }

  held(): boolean {
    return [...this.predicates].some((holds) => holds());
  }
}
