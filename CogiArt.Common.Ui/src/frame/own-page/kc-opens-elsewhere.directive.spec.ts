// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcOpensElsewhereDirective } from './kc-opens-elsewhere.directive';

@Component({
  imports: [KcOpensElsewhereDirective],
  template: `<input type="checkbox" [kcOpensElsewhere]="action()" kcOpensElsewhereLabel="Open own page" />`,
})
class HostComponent {
  readonly action = signal<(() => void) | null>(null);
}

describe('KcOpensElsewhereDirective', () => {
  const render = () => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    return { fixture, box: (fixture.nativeElement as HTMLElement).querySelector('input')! };
  };

  it('leaves the field alone without an action', () => {
    const { box } = render();

    box.click();

    expect(box.checked).toBe(true);
    expect(box.getAttribute('aria-readonly')).toBeNull();
  });

  it('keeps the value, says it is read only and runs the action on a press and on Enter', () => {
    const { fixture, box } = render();
    const open = vi.fn();
    fixture.componentInstance.action.set(open);
    fixture.detectChanges();

    box.click();
    box.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', cancelable: true }));
    box.dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', cancelable: true }));

    expect(box.checked).toBe(false);
    expect(box.disabled).toBe(false);
    expect(box.getAttribute('aria-readonly')).toBe('true');
    expect(box.getAttribute('aria-description')).toBe('Open own page');
    expect(open).toHaveBeenCalledTimes(2);
  });
});
