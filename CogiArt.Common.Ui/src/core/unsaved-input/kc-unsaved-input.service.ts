// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the shown cards hold that would be lost: input that is saved by a command, and values the app shows only once (recovery
 * codes, tokens, one-time codes). A report says so through signals only; the service holds no value itself.
 * @param hasUnsavedInput - Some report holds input or a value shown once
 * @param hasOnceValue - Some report holds a value that cannot be shown again
 * @param register - Adds a report and returns the function that removes it
 */
import { computed, Injectable, signal } from '@angular/core';
import { KcUnsavedReport } from './kc-unsaved-report.interface';

@Injectable({ providedIn: 'root' })
export class KcUnsavedInputService {
  private readonly reports = signal<ReadonlySet<KcUnsavedReport>>(new Set());

  readonly hasOnceValue = computed(() => [...this.reports()].some((report) => report.once?.() === true));
  readonly hasUnsavedInput = computed(() => this.hasOnceValue() || [...this.reports()].some((report) => report.input?.() === true));

  register(report: KcUnsavedReport): () => void {
    this.reports.update((current) => new Set(current).add(report));
    return () =>
      this.reports.update((current) => {
        const next = new Set(current);
        next.delete(report);
        return next;
      });
  }
}
