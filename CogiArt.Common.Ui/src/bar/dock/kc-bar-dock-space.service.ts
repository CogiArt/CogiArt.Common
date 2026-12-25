// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How much room the bar dock takes at the bottom of the main area, so the page can leave as much free below its content. The dock
 * reports it, the app frame reads it (barSpace). Nothing is stored.
 * @param height - The height of the dock in whole pixels; null while no dock is shown
 */
import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class KcBarDockSpaceService {
  private readonly current = signal<number | null>(null);

  readonly height = this.current.asReadonly();

  report(height: number | null): void {
    this.current.set(height);
  }
}
