// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The search field of a card header of the AI settings (kc-list-search): one joined input group of a search input with the
 * placeholder "Name eingeben" and a filled magnifier button attached to its end (look: global class container-search). The term
 * is passed on as it is typed, on Enter and on the button, trimmed; the card filters its list by name with it. It searches nothing on the server.
 * @param inputId - The id of the input, unique on the page
 * @param termChange - Emits the trimmed term; empty shows the whole list
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { COMMAND_ICONS } from '../../../core';

@Component({
  selector: 'kc-list-search',
  imports: [TranslateModule, FaIconComponent],
  templateUrl: './kc-list-search.component.html',
  styleUrl: './kc-list-search.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcListSearchComponent {
  readonly inputId = input.required<string>();
  readonly termChange = output<string>();

  protected readonly icon = COMMAND_ICONS.lookUp;

  protected apply(field: HTMLInputElement): void {
    this.termChange.emit(field.value.trim());
  }
}
