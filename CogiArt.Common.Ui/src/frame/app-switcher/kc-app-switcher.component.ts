// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The switcher in the head of a page in a plain browser: one sign per app of the shared sign-in, the own one in its colour, the house
 * last. On a page of the house (KC_SWITCHER_AT_HOUSE) no app is the own one, and the house is marked on its settings only. What a click does is up to KcAppSwitcherService of the frame.
 * @param entries - The other apps and the house
 * @param ownName - The name of this app
 * @param ownRole - Its role
 * @param inSettings - The page is the settings, so another app opens at its settings too
 * @param settingsPath - The route of the settings of this page
 */
import { NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { KcAppEntry } from './kc-app-entry.interface';
import { kcAppSwitcherItems, kcHouseSwitcherItems } from './kc-app-switcher-items.helper';
import { KcAppSwitcherService } from './kc-app-switcher.service';
import { KC_SWITCHER_AT_HOUSE } from './kc-switcher-at-house.token';

@Component({
  selector: 'kc-app-switcher',
  imports: [NgbTooltip, NgComponentOutlet, NgTemplateOutlet, RouterLink, TranslateModule],
  templateUrl: './kc-app-switcher.component.html',
  styleUrl: './kc-app-switcher.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcAppSwitcherComponent {
  readonly entries = input.required<readonly KcAppEntry[]>();
  readonly ownName = input.required<string>();
  readonly ownRole = input.required<string | null>();
  readonly inSettings = input(false);
  readonly settingsPath = input.required<string>();

  protected readonly switcher = inject(KcAppSwitcherService);

  private readonly atHouse = inject(KC_SWITCHER_AT_HOUSE);

  protected readonly items = computed(() =>
    this.atHouse
      ? kcHouseSwitcherItems(this.ownName(), this.entries(), this.inSettings(), this.settingsPath())
      : kcAppSwitcherItems({ name: this.ownName(), role: this.ownRole() }, this.entries(), this.inSettings()),
  );
}
