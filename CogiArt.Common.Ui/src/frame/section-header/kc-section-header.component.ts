// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The header of a page section: the title with a thin line below, as a level-2 heading. Inside the own content of kc-app-sections it is
 * one step smaller. With an expanded state it holds one
 * button with an arrow that opens and closes the section; the page keeps which sections are open and shows or hides the body.
 * With a fold key the header keeps that state itself and has the look of a settings page (capitals): the section starts open, nothing
 * is stored, the page hides its body with [hidden]="!fold.open()" (#fold="kcFold"), and KC_FOLD_ALL_EVENT opens or closes it
 * unless its page is hidden. A jump to the section calls unfold() first.
 * @param heading - The translated section title
 * @param icon - Component shown before the title; null shows the icon of the role, or none without a role
 * @param role - Role of the app the section belongs to; it gives the heading that role's icon and colour
 * @param expanded - Whether the section is open; null makes a plain heading that cannot be folded
 * @param controls - Id of the section body the button opens and closes (for aria-controls)
 * @param toggled - Emits when the button is activated
 * @param foldKey - Name of a section that folds by itself, e.g. '<app>.<section>'; empty folds only with an expanded state
 * @param open - Whether a section with a fold key is open
 */
import { DOCUMENT, NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, input, output, signal, Type } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faAngleDown, faAngleRight } from '@fortawesome/free-solid-svg-icons';
import { kcBarRoleStyle } from '../../bar/kc-bar-role-style.helper';
import { KcBarRoleName } from '../../bar/kc-bar-role.type';
import { KC_FOLD_ALL_EVENT } from '../kc-fold-all.constants';

@Component({
  selector: 'kc-section-header',
  imports: [NgComponentOutlet, NgTemplateOutlet, FaIconComponent],
  templateUrl: './kc-section-header.component.html',
  styleUrl: './kc-section-header.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  exportAs: 'kcFold',
  host: { '[class.section-of-app]': 'role() !== null', '[class.section-folding]': "foldKey() !== ''" },
})
export class KcSectionHeaderComponent {
  readonly heading = input.required<string>();
  readonly icon = input<Type<unknown> | null>(null);
  readonly role = input<KcBarRoleName | null>(null);
  readonly expanded = input<boolean | null>(null);
  readonly controls = input('');
  readonly toggled = output<void>();
  readonly foldKey = input('');

  private readonly unfolded = signal(true);
  readonly open = this.unfolded.asReadonly();
  protected readonly state = computed(() => (this.foldKey() === '' ? this.expanded() : this.unfolded()));

  protected readonly shownIcon = computed<Type<unknown> | null>(() => {
    const role = this.role();
    return this.icon() ?? (role === null ? null : kcBarRoleStyle(role).icon);
  });
  protected readonly roleClass = computed(() => (this.role() === null ? '' : `section-role-${this.role()}`));
  protected readonly angleDown = faAngleDown;
  protected readonly angleRight = faAngleRight;

  constructor() {
    const document = inject(DOCUMENT);
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const foldAll = (event: Event): void => {
      const open: unknown = (event as CustomEvent<{ open?: unknown } | null>).detail?.open;
      if (this.foldKey() !== '' && typeof open === 'boolean' && host.closest('[hidden]') === null) this.unfolded.set(open);
    };
    document.addEventListener(KC_FOLD_ALL_EVENT, foldAll);
    inject(DestroyRef).onDestroy(() => document.removeEventListener(KC_FOLD_ALL_EVENT, foldAll));
  }

  unfold(): void {
    this.unfolded.set(true);
  }

  protected toggle(): void {
    if (this.foldKey() !== '') this.unfolded.update((open) => !open);
    this.toggled.emit();
  }
}
