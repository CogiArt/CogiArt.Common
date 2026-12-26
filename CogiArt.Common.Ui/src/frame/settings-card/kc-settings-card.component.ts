// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A settings card: a head with the title and its icon commands, a line and a body that scrolls when the card is lower than its
 * content. It looks like the other cards of the library (same head, line, body and surface); the page places it and gives it a width.
 * @param heading - The translated title of the card
 * @param headingHidden - Keeps the title for screen readers only, where the section above already shows the same words
 * @param kcSettingsCardCommands - Projected commands at the end of the head
 */
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { KcCardIdService } from '../kc-card-id.service';

@Component({
  selector: 'kc-settings-card',
  templateUrl: './kc-settings-card.component.html',
  styleUrl: './kc-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcSettingsCardComponent {
  readonly heading = input.required<string>();
  readonly headingHidden = input(false);

  protected readonly headingId = inject(KcCardIdService).next('kc-settings-card');
}
