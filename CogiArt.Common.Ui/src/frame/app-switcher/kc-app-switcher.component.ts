// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The switcher in the head of a page in a plain browser: one sign per app of the shared sign-in, the own one in its colour, the house
 * last. A click asks about unsaved input as leaving a page does, and about what the app holds beyond its pages (KC_HELD_ON_APP_SWITCH), and then opens the other app in the same tab; with a modifier key the
 * browser opens its link in a tab of its own and this page stays.
 * @param entries - The other apps and the house
 * @param ownName - The name of this app
 * @param ownRole - Its role
 * @param inSettings - The page is the settings, so another app opens at its settings too
 */
import { DOCUMENT, NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { KcKeepPageService } from '../../core/shell/kc-keep-page.service';
import { injectKcUnsavedState } from '../leave-guard/kc-inject-unsaved-state.helper';
import { KcLeaveQuestionService } from '../leave-guard/kc-leave-question.service';
import { KcAppEntry } from './kc-app-entry.interface';
import { kcAppSwitcherItems } from './kc-app-switcher-items.helper';
import { KC_HELD_ON_APP_SWITCH } from './kc-held-on-app-switch.token';

@Component({
  selector: 'kc-app-switcher',
  imports: [NgbTooltip, NgComponentOutlet, NgTemplateOutlet, TranslateModule],
  templateUrl: './kc-app-switcher.component.html',
  styleUrl: './kc-app-switcher.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcAppSwitcherComponent {
  readonly entries = input.required<readonly KcAppEntry[]>();
  readonly ownName = input.required<string>();
  readonly ownRole = input.required<string | null>();
  readonly inSettings = input(false);

  private readonly view = inject(DOCUMENT).defaultView;
  private readonly keptPage = inject(KcKeepPageService);
  private readonly question = inject(KcLeaveQuestionService);
  private readonly unsaved = injectKcUnsavedState();
  private readonly held = inject(KC_HELD_ON_APP_SWITCH);

  protected readonly items = computed(() =>
    kcAppSwitcherItems({ name: this.ownName(), role: this.ownRole() }, this.entries(), this.inSettings()),
  );

  protected async open(event: MouseEvent, address: string): Promise<void> {
    if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    const state = this.unsaved() ?? (this.held() ? 'input' : null);
    if (state !== null && !(await this.question.ask(state === 'once'))) return;
    this.keptPage.run(() => this.view?.location.assign(address));
  }
}
