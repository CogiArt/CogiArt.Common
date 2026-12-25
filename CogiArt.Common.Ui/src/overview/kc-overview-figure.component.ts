// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The figure of a small overview card: a round symbol, a big number (or word) and a short text below it, which is projected. A calm
 * figure is greyed: there is nothing to do.
 * @param icon - The symbol
 * @param tone - Info or warning colours of the symbol
 * @param value - The number or word, already formatted
 * @param calm - True to grey it
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { IconDefinition } from '@fortawesome/free-solid-svg-icons';
import { KcOverviewTone } from './kc-overview-tone.type';

@Component({
  selector: 'kc-overview-figure',
  imports: [FaIconComponent],
  template: `<div class="hero" [class.calm]="calm()">
    <span [class]="'hero-icon tone-' + tone()" aria-hidden="true"><fa-icon [icon]="icon()" /></span>
    <div class="hero-text">
      <p class="hero-number">{{ value() }}</p>
      <p class="hero-sub"><ng-content /></p>
    </div>
  </div>`,
  styleUrl: './kc-overview-figure.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOverviewFigureComponent {
  readonly icon = input.required<IconDefinition>();
  readonly tone = input<KcOverviewTone>('info');
  readonly value = input.required<string>();
  readonly calm = input(false);
}
