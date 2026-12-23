// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the shown cards hold that would be lost: input that is saved by a command, and values the app shows only once (recovery
 * codes, tokens, one-time codes). A report says so through signals only; the service holds no value itself. While something
 * would be lost, and only then, the window asks before it is closed or reloaded
 * (not for a navigation run through KcKeepPageService). Reports are followed as their signals change;
 * a watched predicate is read again after every render. state() is the one answer for the leave guard and the section jump.
 * @param hasUnsavedInput - Some report holds input or a value shown once
 * @param hasOnceValue - Some report holds a value that cannot be shown again
 * @param state - 'once' while a value shown once would be lost, 'input' while anything else would be, else null
 * @param register - Adds a report and returns the function that removes it
 * @param watch - Adds a plain predicate that counts like a report of input, and returns the function that removes it
 */
import { DOCUMENT } from '@angular/common';
import { afterEveryRender, computed, DestroyRef, effect, inject, Injectable, signal } from '@angular/core';
import { KcKeepPageService } from '../shell/kc-keep-page.service';
import { KcUnsavedReport } from './kc-unsaved-report.interface';
import { KcUnsavedState } from './kc-unsaved-state.type';

const UNLOAD_EVENT = 'beforeunload';

@Injectable({ providedIn: 'root' })
export class KcUnsavedInputService {
  private readonly reports = signal<ReadonlySet<KcUnsavedReport>>(new Set());
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly keptPage = inject(KcKeepPageService);
  private readonly predicates = new Set<() => boolean>();
  private asking = false;

  readonly hasOnceValue = computed(() => [...this.reports()].some((report) => report.once?.() === true));
  readonly hasUnsavedInput = computed(() => this.hasOnceValue() || [...this.reports()].some((report) => report.input?.() === true));

  constructor() {
    effect(() => this.followState());
    afterEveryRender(() => this.followState());
    inject(DestroyRef).onDestroy(() => this.listen(false));
  }

  register(report: KcUnsavedReport): () => void {
    this.reports.update((current) => new Set(current).add(report));
    return () =>
      this.reports.update((current) => {
        const next = new Set(current);
        next.delete(report);
        return next;
      });
  }

  watch(predicate: () => boolean): () => void {
    this.predicates.add(predicate);
    return () => {
      this.predicates.delete(predicate);
      this.followState();
    };
  }

  state(): KcUnsavedState | null {
    if (this.hasOnceValue()) return 'once';
    return this.wouldLose() ? 'input' : null;
  }

  private readonly ask = (event: Event): void => {
    if (!this.keptPage.consume() && this.wouldLose()) event.preventDefault();
  };

  private wouldLose(): boolean {
    return this.hasUnsavedInput() || [...this.predicates].some((predicate) => predicate());
  }

  private followState(): void {
    this.listen(this.wouldLose());
  }

  private listen(wanted: boolean): void {
    if (wanted === this.asking || this.view === null) return;
    this.asking = wanted;
    if (wanted) this.view.addEventListener(UNLOAD_EVENT, this.ask);
    else this.view.removeEventListener(UNLOAD_EVENT, this.ask);
  }
}
