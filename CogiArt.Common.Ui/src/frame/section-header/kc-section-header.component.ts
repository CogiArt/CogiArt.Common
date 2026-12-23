// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The header of a page section: the title with a thin line below, as a level-2 heading. Inside the own content of kc-app-sections it is
 * one step smaller. With an expanded state it holds one
 * button with an arrow that opens and closes the section; the page keeps which sections are open and shows or hides the body.
 * @param heading - The translated section title
 * @param icon - Component shown before the title; null shows the icon of the role, or none without a role
 * @param role - Role of the app the section belongs to; it gives the heading that role's icon and colour
 * @param expanded - Whether the section is open; null makes a plain heading that cannot be folded
 * @param controls - Id of the section body the button opens and closes (for aria-controls)
 * @param toggled - Emits when the button is activated
 */
import { NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output, Type } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faAngleDown, faAngleRight } from '@fortawesome/free-solid-svg-icons';
import { kcBarRoleStyle } from '../../bar/kc-bar-role-style.helper';
import { KcBarRoleName } from '../../bar/kc-bar-role.type';

@Component({
  selector: 'kc-section-header',
  imports: [NgComponentOutlet, NgTemplateOutlet, FaIconComponent],
  templateUrl: './kc-section-header.component.html',
  styleUrl: './kc-section-header.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.section-of-app]': 'role() !== null' },
})
export class KcSectionHeaderComponent {
  readonly heading = input.required<string>();
  readonly icon = input<Type<unknown> | null>(null);
  readonly role = input<KcBarRoleName | null>(null);
  readonly expanded = input<boolean | null>(null);
  readonly controls = input('');
  readonly toggled = output<void>();

  protected readonly shownIcon = computed<Type<unknown> | null>(() => {
    const role = this.role();
    return this.icon() ?? (role === null ? null : kcBarRoleStyle(role).icon);
  });
  protected readonly roleClass = computed(() => (this.role() === null ? '' : `section-role-${this.role()}`));
  protected readonly angleDown = faAngleDown;
  protected readonly angleRight = faAngleRight;
}
