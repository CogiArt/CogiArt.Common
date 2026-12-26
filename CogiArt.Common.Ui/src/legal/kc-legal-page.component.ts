// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A legal page of an app (imprint, privacy and the like): one column of plain text built from the sections the app names by
 * translation keys, so every app's pages look alike while the words stay with the app.
 * @param titleKey - Translation key of the page title
 * @param titleId - Id of the title, by which a window around the page names itself
 * @param sections - The parts of the page in their order
 * @param params - Values filled into every text, such as the name of the app
 * @param alone - True: the page stands alone as a card over the backdrop; false: a plain column, as inside a legal window
 */
import { booleanAttribute, ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { KcLegalSection } from './kc-legal-section.interface';

@Component({
  selector: 'kc-legal-page',
  imports: [RouterLink, TranslateModule],
  templateUrl: './kc-legal-page.component.html',
  styleUrl: './kc-legal-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.kc-legal-alone]': 'alone()' },
})
export class KcLegalPageComponent {
  readonly titleKey = input.required<string>();
  readonly titleId = input('kc-legal-title');
  readonly sections = input.required<readonly KcLegalSection[]>();
  readonly params = input<Readonly<Record<string, string>>>({});
  readonly alone = input(false, { transform: booleanAttribute });
}
