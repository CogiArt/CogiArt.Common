// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A card for one item of a list (a note, a draft, a conversation): an icon, the title and a line of meta data with the item's
 * commands beside them, a row of labels, a line, the text and a foot. Every part but the title is projected and may be left out.
 * @param heading - Title of the item; it names the card
 * @param kcNoteCardIcon - Projected icon before the title
 * @param kcNoteCardMeta - Projected meta data under the title
 * @param kcNoteCardCommands - Projected commands at the top right
 * @param kcNoteCardBadges - Projected labels (the global class chip fits)
 * @param kcNoteCardFoot - Projected foot, at the end of the bottom edge
 */
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { KcCardIdService } from '../kc-card-id.service';

@Component({
  selector: 'kc-note-card',
  templateUrl: './kc-note-card.component.html',
  styleUrl: './kc-note-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcNoteCardComponent {
  readonly heading = input.required<string>();

  protected readonly headingId = inject(KcCardIdService).next('kc-note-card');
}
