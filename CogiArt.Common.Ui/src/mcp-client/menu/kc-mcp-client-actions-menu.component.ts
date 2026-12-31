// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Actions menu of a connection (kc-mcp-client-actions-menu): an icon button that opens a list of further actions, built as a menu
 * button. Enter, Space and ArrowDown open it on the first item, ArrowUp on the last; in the list the arrows move (wrapping, skipping
 * disabled items), Home and End jump, Escape closes and gives the focus back to the button, Tab closes and lets the focus move on, a
 * click outside closes it. Choosing an item closes the menu, gives the focus back and emits the item's action. When no item can be
 * chosen the button is disabled; while a check runs it only says that it is unavailable, so it keeps the focus. The open list stays
 * inside its card and the viewport: it grows to the left from the button, flips to grow to the right (and above the button) when there
 * is no room, and caps its width when it fits on neither side; after a cap the list is taller, so its height is measured again.
 * @param menuId - Unique id of the list, referenced by aria-controls
 * @param label - Translated accessible name and tooltip of the button
 * @param items - The entries of the menu
 * @param waiting - A check runs: no item can be chosen for now
 * @param chosen - Emits the action of the chosen entry
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  input,
  output,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { KcIconCommandDirective } from '../../core';
import { MCP_CLIENT_ICONS } from '../connections/mcp-client-icons.constants';
import { McpClientMenuItem } from './mcp-client-menu-item.interface';
import { McpClientMenuBox } from './mcp-client-menu-box.interface';
import { mcpClientMenuPlacement } from './mcp-client-menu-placement.helper';
import { McpClientMenuPlacement } from './mcp-client-menu-placement.interface';

const FORWARD = 1;
const BACKWARD = -1;
const BEFORE_FIRST = -1;
const KEY_ENTER = 'Enter';
const KEY_SPACE = ' ';
const KEY_DOWN = 'ArrowDown';
const KEY_UP = 'ArrowUp';
const KEY_HOME = 'Home';
const KEY_END = 'End';
const KEY_ESCAPE = 'Escape';
const KEY_TAB = 'Tab';
const BOUNDING_CARD = '.card';
const DEFAULT_PLACEMENT: McpClientMenuPlacement = { horizontal: 'end', vertical: 'below', maxWidth: null };

@Component({
  selector: 'kc-mcp-client-actions-menu',
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective],
  templateUrl: './kc-mcp-client-actions-menu.component.html',
  styleUrl: './kc-mcp-client-actions-menu.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:click)': 'onDocumentClick($event)' },
})
export class KcMcpClientActionsMenuComponent {
  readonly menuId = input.required<string>();
  readonly label = input.required<string>();
  readonly items = input.required<readonly McpClientMenuItem[]>();
  readonly waiting = input(false);
  readonly chosen = output<string>();

  protected readonly icons = MCP_CLIENT_ICONS;
  protected readonly open = signal(false);
  protected readonly placement = signal<McpClientMenuPlacement>(DEFAULT_PLACEMENT);
  protected readonly allDisabled = computed(() => this.items().every((item) => item.disabled));
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');
  private readonly entries = viewChildren<ElementRef<HTMLButtonElement>>('entry');
  private readonly list = viewChild<ElementRef<HTMLElement>>('list');

  protected toggle(): void {
    if (this.open()) {
      this.close(true);
      return;
    }
    this.show(FORWARD);
  }

  protected onTriggerKey(event: KeyboardEvent): void {
    if (event.key === KEY_ENTER || event.key === KEY_SPACE || event.key === KEY_DOWN) {
      event.preventDefault();
      this.show(FORWARD);
    } else if (event.key === KEY_UP) {
      event.preventDefault();
      this.show(BACKWARD);
    } else if (event.key === KEY_ESCAPE && this.open()) {
      event.preventDefault();
      this.close(true);
    }
  }

  protected onItemKey(event: KeyboardEvent, index: number): void {
    switch (event.key) {
      case KEY_DOWN:
        event.preventDefault();
        this.focusFrom(index, FORWARD);
        break;
      case KEY_UP:
        event.preventDefault();
        this.focusFrom(index, BACKWARD);
        break;
      case KEY_HOME:
        event.preventDefault();
        this.focusFrom(BEFORE_FIRST, FORWARD);
        break;
      case KEY_END:
        event.preventDefault();
        this.focusFrom(this.items().length, BACKWARD);
        break;
      case KEY_ESCAPE:
        event.preventDefault();
        this.close(true);
        break;
      case KEY_TAB:
        this.close(false);
        break;
    }
  }

  protected pick(item: McpClientMenuItem): void {
    if (item.disabled) return;
    this.close(true);
    this.chosen.emit(item.action);
  }

  protected onDocumentClick(event: MouseEvent): void {
    if (!this.open() || this.host.nativeElement.contains(event.target as Node | null)) return;
    this.close(false);
  }

  private show(direction: number): void {
    if (this.allDisabled()) return;
    this.placement.set(DEFAULT_PLACEMENT);
    this.open.set(true);
    const start = direction === FORWARD ? BEFORE_FIRST : this.items().length;
    afterNextRender(
      () => {
        this.place();
        this.focusFrom(start, direction);
      },
      { injector: this.injector },
    );
  }

  private place(): void {
    const list = this.list()?.nativeElement;
    if (!list) return;
    const trigger = this.trigger().nativeElement.getBoundingClientRect();
    const bounds = this.bounds();
    const first = mcpClientMenuPlacement(trigger, bounds, list.getBoundingClientRect());
    this.placement.set(first);
    if (first.maxWidth === null) return;
    afterNextRender(
      () => {
        const capped = list.getBoundingClientRect();
        const vertical = mcpClientMenuPlacement(trigger, bounds, { width: first.maxWidth ?? capped.width, height: capped.height }).vertical;
        this.placement.set({ ...first, vertical });
      },
      { injector: this.injector },
    );
  }

  private bounds(): McpClientMenuBox {
    const viewport: McpClientMenuBox = { left: 0, top: 0, right: window.innerWidth, bottom: window.innerHeight };
    const card = this.host.nativeElement.closest(BOUNDING_CARD)?.getBoundingClientRect();
    if (!card) return viewport;
    return {
      left: Math.max(viewport.left, card.left),
      top: card.top,
      right: Math.min(viewport.right, card.right),
      bottom: card.bottom,
    };
  }

  private close(refocus: boolean): void {
    this.open.set(false);
    if (refocus) this.trigger().nativeElement.focus();
  }

  private focusFrom(index: number, direction: number): void {
    const items = this.items();
    const count = items.length;
    for (let step = 1; step <= count; step++) {
      const next = (((index + direction * step) % count) + count) % count;
      if (!items[next].disabled) {
        this.entries()[next]?.nativeElement.focus();
        return;
      }
    }
  }
}
