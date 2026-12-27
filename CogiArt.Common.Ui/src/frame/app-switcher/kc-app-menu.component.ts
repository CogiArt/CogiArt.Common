// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The menu of all apps at the symbol in the head: a small arrow button beside the symbol opens it, and the frame opens it for a
 * right click or the context key on the symbol itself. One entry per app with its symbol in the colour of its role and its name,
 * the one in front marked. Closing gives the focus back to what opened it.
 * @param items - The apps in the order they are shown; an entry with an address is a link, any other a button
 * @param chosen - The chosen entry with its click
 */
import { DOCUMENT, NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import { afterNextRender, ChangeDetectionStrategy, Component, ElementRef, inject, Injector, input, output, viewChild } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faAngleDown } from '@fortawesome/free-solid-svg-icons';
import { NgbDropdown, NgbDropdownAnchor, NgbDropdownItem, NgbDropdownMenu } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { KcAppMenuChoice } from './kc-app-menu-choice.interface';
import { KcAppSwitcherItem } from './kc-app-switcher-item.interface';

@Component({
  selector: 'kc-app-menu',
  imports: [NgComponentOutlet, NgTemplateOutlet, FaIconComponent, NgbDropdown, NgbDropdownAnchor, NgbDropdownItem, NgbDropdownMenu, TranslateModule],
  templateUrl: './kc-app-menu.component.html',
  styleUrl: './kc-app-menu.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcAppMenuComponent {
  readonly items = input.required<readonly KcAppSwitcherItem[]>();
  readonly chosen = output<KcAppMenuChoice>();

  protected readonly arrow = faAngleDown;
  private readonly document = inject(DOCUMENT);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly injector = inject(Injector);
  private readonly dropdown = viewChild.required(NgbDropdown);
  private readonly toggle = viewChild.required<ElementRef<HTMLButtonElement>>('toggle');
  private opener: HTMLElement | null = null;

  open(opener: HTMLElement): void {
    this.opener = opener;
    this.dropdown().open();
  }

  protected press(): void {
    this.opener = null;
    this.dropdown().toggle();
  }

  protected openChanged(open: boolean): void {
    if (open) {
      afterNextRender(
        () => (this.host.querySelector<HTMLElement>('[aria-current]') ?? this.host.querySelector<HTMLElement>('[role=menuitem]'))?.focus(),
        { injector: this.injector },
      );
      return;
    }
    // After the dropdown has moved the focus itself (Escape puts it on the arrow).
    queueMicrotask(() => this.giveFocusBack());
  }

  private giveFocusBack(): void {
    const active = this.document.activeElement;
    if (active !== null && active !== this.document.body && !this.host.contains(active)) return;
    this.opener?.focus();
    if (this.opener === null || this.document.activeElement !== this.opener) this.toggle().nativeElement.focus();
    this.opener = null;
  }
}
