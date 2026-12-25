// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The other apps for the frame it is provided in. It asks once per frame, and only in a plain browser, with a full session of an app
 * whose owner signs in at the house, or of the house itself (KC_SWITCHER_AT_HOUSE); otherwise, and after any failure, there is nothing to switch to and nobody is told.
 * A click on another app or the house asks about unsaved input as leaving a page does, and about what the app holds beyond its pages
 * (KC_HELD_ON_APP_SWITCH), and then opens it in the same tab; with a modifier key the browser opens the link in a tab of its own.
 * @param entries - What the server named
 * @param offered - Whether the frame shows the switcher
 * @param houseOrigin - Where the house is, for an app of its own too; null while it is not known or the session may not ask
 */
import { DOCUMENT } from '@angular/common';
import { computed, DestroyRef, effect, inject, Injectable, Injector, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KcSessionKindValue } from '../../core/session/kc-session-kind.constants';
import { kcSessionKind } from '../../core/session/kc-session-kind.state';
import { KcSessionRestrictionService } from '../../core/session/kc-session-restriction.service';
import { KcKeepPageService } from '../../core/shell/kc-keep-page.service';
import { KcShellHostService } from '../../core/shell/kc-shell-host.service';
import { injectKcUnsavedState } from '../leave-guard/kc-inject-unsaved-state.helper';
import { KcLeaveQuestionService } from '../leave-guard/kc-leave-question.service';
import { DataAppSwitcherService } from './data-app-switcher.service';
import { KcAppEntry } from './kc-app-entry.interface';
import { KC_HOUSE_ROLE, KC_MIN_APPS_TO_SWITCH } from './kc-app-switcher.constants';
import { KC_HELD_ON_APP_SWITCH } from './kc-held-on-app-switch.token';
import { KC_SWITCHER_AT_HOUSE } from './kc-switcher-at-house.token';

const OWN_APP = 1;

@Injectable()
export class KcAppSwitcherService {
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly hosted = inject(KcShellHostService).isHosted;
  private readonly restriction = inject(KcSessionRestrictionService);
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly keptPage = inject(KcKeepPageService);
  private readonly question = inject(KcLeaveQuestionService);
  private readonly unsaved = injectKcUnsavedState();
  private readonly held = inject(KC_HELD_ON_APP_SWITCH);
  private readonly atHouse = inject(KC_SWITCHER_AT_HOUSE);
  private readonly sessionKind = this.atHouse ? KcSessionKindValue.OWN : KcSessionKindValue.HOUSE;
  private readonly named = signal<readonly KcAppEntry[]>([]);
  private readonly mayAsk = computed(
    () => !this.hosted() && kcSessionKind() === this.sessionKind && !this.restriction.restricted(),
  );
  private asked = false;

  readonly entries = this.named.asReadonly();
  readonly offered = computed(
    () => this.mayAsk() && this.named().filter((entry) => entry.role !== KC_HOUSE_ROLE).length + OWN_APP >= KC_MIN_APPS_TO_SWITCH,
  );
  readonly houseOrigin = computed(() =>
    this.mayAsk() ? (this.named().find((entry) => entry.role === KC_HOUSE_ROLE)?.origin ?? null) : null,
  );

  constructor() {
    effect(() => {
      if (this.mayAsk()) untracked(() => this.ask());
    });
  }

  async open(event: MouseEvent, address: string): Promise<void> {
    if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    const state = this.unsaved() ?? (this.held() ? 'input' : null);
    if (state !== null && !(await this.question.ask(state === 'once'))) return;
    this.keptPage.run(() => this.view?.location.assign(address));
  }

  private ask(): void {
    if (this.asked) return;
    this.asked = true;
    const api = this.injector.get(DataAppSwitcherService);
    (this.atHouse ? api.houseApps() : api.apps())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (entries) => this.named.set(entries), error: () => this.named.set([]) });
  }
}
