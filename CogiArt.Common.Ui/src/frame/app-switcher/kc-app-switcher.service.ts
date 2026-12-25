// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The other apps for the frame it is provided in. It asks once per frame, and only in a plain browser, with a full session of an app
 * whose owner signs in at the house; otherwise, and after any failure, there is nothing to switch to and nobody is told.
 * @param entries - What the server named
 * @param offered - Whether the frame shows the switcher
 */
import { computed, DestroyRef, effect, inject, Injectable, Injector, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KcSessionKindValue } from '../../core/session/kc-session-kind.constants';
import { kcSessionKind } from '../../core/session/kc-session-kind.state';
import { KcSessionRestrictionService } from '../../core/session/kc-session-restriction.service';
import { KcShellHostService } from '../../core/shell/kc-shell-host.service';
import { DataAppSwitcherService } from './data-app-switcher.service';
import { KcAppEntry } from './kc-app-entry.interface';
import { KC_HOUSE_ROLE, KC_MIN_APPS_TO_SWITCH } from './kc-app-switcher.constants';

const OWN_APP = 1;

@Injectable()
export class KcAppSwitcherService {
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly hosted = inject(KcShellHostService).isHosted;
  private readonly restriction = inject(KcSessionRestrictionService);
  private readonly named = signal<readonly KcAppEntry[]>([]);
  private readonly mayAsk = computed(
    () => !this.hosted() && kcSessionKind() === KcSessionKindValue.HOUSE && !this.restriction.restricted(),
  );
  private asked = false;

  readonly entries = this.named.asReadonly();
  readonly offered = computed(
    () => this.mayAsk() && this.named().filter((entry) => entry.role !== KC_HOUSE_ROLE).length + OWN_APP >= KC_MIN_APPS_TO_SWITCH,
  );

  constructor() {
    effect(() => {
      if (this.mayAsk()) untracked(() => this.ask());
    });
  }

  private ask(): void {
    if (this.asked) return;
    this.asked = true;
    this.injector
      .get(DataAppSwitcherService)
      .apps()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (entries) => this.named.set(entries), error: () => this.named.set([]) });
  }
}
