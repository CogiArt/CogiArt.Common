// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one call a card keeps while the owner gives the proof the server asked for, with the sentence that says what happens then.
 * It is kept for five minutes, then dropped with whatever it holds (a typed secret among it) and reported as lapsed. Create it
 * in a field of the card (it needs the injection context) and hand it to kc-step-up-again.
 */
import { computed, DestroyRef, inject, NgZone, signal } from '@angular/core';
import { KcAfterProof } from './kc-after-proof.interface';
import { KC_STEP_UP_CALL_KEPT_MS } from './kc-step-up.constants';

export class KcKeptCall {
  private readonly zone = inject(NgZone);
  private readonly held = signal<{ readonly run: () => void; readonly after: KcAfterProof } | null>(null);
  private readonly expired = signal(false);
  private timer: ReturnType<typeof setTimeout> | undefined;

  readonly after = computed(() => this.held()?.after ?? null);
  readonly lapsed = this.expired.asReadonly();
  /** True while the step or the sentence about the lapse is to be shown. */
  readonly shown = computed(() => this.held() !== null || this.expired());

  constructor() {
    inject(DestroyRef).onDestroy(() => this.drop());
  }

  keep(run: () => void, after: KcAfterProof): void {
    this.drop();
    this.held.set({ run, after });
    // Outside the zone: five waiting minutes must not keep the app from being stable.
    this.timer = this.zone.runOutsideAngular(() => setTimeout(() => this.zone.run(() => this.lapse()), KC_STEP_UP_CALL_KEPT_MS));
  }

  proven(): void {
    const held = this.held();
    this.drop();
    held?.run();
  }

  drop(): void {
    clearTimeout(this.timer);
    this.held.set(null);
    this.expired.set(false);
  }

  private lapse(): void {
    this.held.set(null);
    this.expired.set(true);
  }
}
