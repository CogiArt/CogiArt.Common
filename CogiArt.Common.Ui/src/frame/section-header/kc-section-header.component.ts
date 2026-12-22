// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The header of a page section: the title in capitals with a line below, as a level-2 heading. With an expanded state it holds one
 * button with an arrow that opens and closes the section; the page keeps which sections are open and shows or hides the body.
 * @param heading - The translated section title
 * @param icon - Component shown before the title (for example a role icon); null shows none
 * @param expanded - Whether the section is open; null makes a plain heading that cannot be folded
 * @param controls - Id of the section body the button opens and closes (for aria-controls)
 * @param toggled - Emits when the button is activated
 */
import { NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output, Type } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faAngleDown, faAngleRight } from '@fortawesome/free-solid-svg-icons';

@Component({
  selector: 'kc-section-header',
  imports: [NgComponentOutlet, NgTemplateOutlet, FaIconComponent],
  templateUrl: './kc-section-header.component.html',
  styleUrl: './kc-section-header.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcSectionHeaderComponent {
  readonly heading = input.required<string>();
  readonly icon = input<Type<unknown> | null>(null);
  readonly expanded = input<boolean | null>(null);
  readonly controls = input('');
  readonly toggled = output<void>();

  protected readonly angleDown = faAngleDown;
  protected readonly angleRight = faAngleRight;
}
