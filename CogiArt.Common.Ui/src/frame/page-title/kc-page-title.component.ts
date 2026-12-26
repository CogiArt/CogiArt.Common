// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The title of a page: its one level-1 heading, with the page's commands (usually icon commands) at the far end of the same row.
 * @param heading - The translated title
 * @param headingId - Id of the heading, for aria-labelledby of the page; empty sets none
 * @param foldAll - Adds the two commands that open and close every section with a fold key on the visible page
 * @param kcPageTitleCommands - Projected commands, marked with this attribute
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faAnglesDown, faAnglesUp } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';
import { KcIconCommandDirective } from '../../core/icon-command/kc-icon-command.directive';
import { KC_FOLD_ALL_EVENT } from '../kc-fold-all.constants';

@Component({
  selector: 'kc-page-title',
  imports: [FaIconComponent, TranslateModule, KcIconCommandDirective],
  templateUrl: './kc-page-title.component.html',
  styleUrl: './kc-page-title.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcPageTitleComponent {
  readonly heading = input.required<string>();
  readonly headingId = input('');
  readonly foldAll = input(false);

  private readonly document = inject(DOCUMENT);
  protected readonly expandAllIcon = faAnglesDown;
  protected readonly collapseAllIcon = faAnglesUp;

  protected fold(open: boolean): void {
    this.document.dispatchEvent(new CustomEvent(KC_FOLD_ALL_EVENT, { detail: { open } }));
  }
}
