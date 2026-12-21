// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { faRotate, faTrash } from '@fortawesome/free-solid-svg-icons';
import { settle } from '../../testing/dom.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcMcpClientActionsMenuComponent } from './kc-mcp-client-actions-menu.component';
import { McpClientMenuItem } from './mcp-client-menu-item.interface';

const ITEMS: readonly McpClientMenuItem[] = [
  { action: 'refresh', labelKey: 'mcp-client.refresh-label', labelParams: { name: 'A' }, icon: faRotate, disabled: false, danger: false, className: '' },
  { action: 'delete', labelKey: 'mcp-client.delete-label', labelParams: { name: 'A' }, icon: faTrash, disabled: false, danger: true, className: '' },
];

@Component({
  imports: [KcMcpClientActionsMenuComponent],
  template: `<section class="card"><kc-mcp-client-actions-menu menuId="m1" label="More" [items]="items" /></section>`,
})
class MenuHostComponent {
  readonly items = ITEMS;
}

const rect = (left: number, top: number, width: number, height: number): DOMRect =>
  ({ left, top, right: left + width, bottom: top + height, width, height, x: left, y: top, toJSON: () => ({}) }) as DOMRect;

describe('KcMcpClientActionsMenuComponent placement', () => {
  const open = async (trigger: DOMRect, card: DOMRect, list: DOMRect): Promise<HTMLElement> => {
    vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(function (this: Element) {
      if (this.classList.contains('actions-menu-trigger')) return trigger;
      if (this.classList.contains('card')) return card;
      if (this.classList.contains('actions-menu-list')) return list;
      return rect(0, 0, 0, 0);
    });
    TestBed.configureTestingModule({ imports: [MenuHostComponent], providers: [kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(MenuHostComponent);
    await settle(fixture);
    (fixture.nativeElement.querySelector('.actions-menu-trigger') as HTMLButtonElement).click();
    await settle(fixture);
    return fixture.nativeElement.querySelector('.actions-menu-list') as HTMLElement;
  };

  afterEach(() => vi.restoreAllMocks());

  it('grows to the left from the button when the card has room there', async () => {
    const list = await open(rect(220, 100, 30, 30), rect(0, 0, 256, 800), rect(0, 0, 200, 150));
    expect(list.classList.contains('actions-menu-start')).toBe(false);
    expect(list.classList.contains('actions-menu-above')).toBe(false);
  });

  it('flips to the right edge, opens above and caps its width when a narrow card has no room', async () => {
    const list = await open(rect(60, 700, 30, 30), rect(0, 0, 256, 760), rect(0, 0, 240, 150));
    expect(list.classList.contains('actions-menu-start')).toBe(true);
    expect(list.classList.contains('actions-menu-above')).toBe(true);
    expect(list.style.maxWidth).toBe('196px');
  });

  it('measures the height again after capping the width and opens above when the taller list no longer fits below', async () => {
    let capped = false;
    vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(function (this: Element) {
      if (this.classList.contains('actions-menu-trigger')) return rect(150, 300, 30, 30);
      if (this.classList.contains('card')) return rect(0, 0, 256, 500);
      if (this.classList.contains('actions-menu-list')) {
        capped = capped || (this as HTMLElement).style.maxWidth !== '';
        return capped ? rect(0, 0, 180, 260) : rect(0, 0, 240, 150);
      }
      return rect(0, 0, 0, 0);
    });
    TestBed.configureTestingModule({ imports: [MenuHostComponent], providers: [kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(MenuHostComponent);
    await settle(fixture);
    (fixture.nativeElement.querySelector('.actions-menu-trigger') as HTMLButtonElement).click();
    await settle(fixture);
    await settle(fixture);
    const list = fixture.nativeElement.querySelector('.actions-menu-list') as HTMLElement;
    expect(list.style.maxWidth).toBe('180px');
    expect(list.classList.contains('actions-menu-above')).toBe(true);
  });

  it('opens above when the card ends below the button, even though the viewport has room', async () => {
    const list = await open(rect(220, 400, 30, 30), rect(0, 0, 256, 460), rect(0, 0, 200, 150));
    expect(list.classList.contains('actions-menu-above')).toBe(true);
  });
});
