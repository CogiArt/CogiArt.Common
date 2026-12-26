// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { KcBarFieldDirective } from '../field/kc-bar-field.directive';
import { KcBarComponent } from '../kc-bar.component';
import { KcBarCommand, KcBarContent } from './kc-bar-content.interface';

@Component({
  imports: [KcBarComponent, KcBarFieldDirective],
  template: `<kc-bar role="conduct" roleName="x" [content]="content()" (contentCommand)="commands.push($event)">
    <textarea kcBarField=""></textarea>
  </kc-bar>`,
})
class HostComponent {
  readonly content = signal<KcBarContent>({});
  readonly commands: KcBarCommand[] = [];
}

describe('what an app hands kc-bar as plain data', () => {
  let fixture: ComponentFixture<HostComponent>;
  let element: HTMLElement;

  const show = (content: KcBarContent): void => {
    fixture.componentInstance.content.set(content);
    fixture.detectChanges();
  };
  const one = (selector: string): HTMLElement => element.querySelector<HTMLElement>(selector)!;
  const field = (): HTMLTextAreaElement => element.querySelector('textarea')!;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
    fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    element = fixture.nativeElement as HTMLElement;
  });

  it('draws the buttons in the row, the ones of the field before the ones at the end, and says which was used', () => {
    show({
      buttons: [
        { key: 'settings', id: 'a-settings', icon: 'settings', label: 'Settings', place: 'trailing' },
        { key: 'attach', id: 'a-attach', icon: 'attach', label: 'Attach', place: 'field', disabled: true },
      ],
    });
    const ids = [...element.querySelectorAll('.kc-bar-row > button[id]')].map((button) => button.id);

    expect(ids).toEqual(['a-attach', 'a-settings']);
    expect(one('#a-settings').getAttribute('aria-label')).toBe('Settings');
    expect((one('#a-attach') as HTMLButtonElement).disabled).toBe(true);
    one('#a-settings').click();
    expect(fixture.componentInstance.commands).toEqual([{ kind: 'button', key: 'settings' }]);
  });

  it('gives no id where none is asked for', () => {
    show({ buttons: [{ key: 'x', icon: 'unknown-name', label: 'X', place: 'trailing' }] });

    expect(one('[aria-label="X"]').hasAttribute('id')).toBe(false);
    expect(one('[aria-label="X"] svg')).not.toBeNull();
  });

  it('announces an error at once, everything else politely, and a quiet line not at all', () => {
    show({
      status: [
        { key: 'a', id: 's-busy', kind: 'busy', place: 'below', text: 'Working' },
        { key: 'b', id: 's-quiet', kind: 'hint', place: 'below', text: 'Decide', quiet: true },
        { key: 'c', id: 's-error', kind: 'error', place: 'line', text: 'Failed', detail: 'Failed because', title: 'Failed because' },
      ],
    });

    expect([one('#s-busy').getAttribute('role'), one('#s-quiet').getAttribute('role'), one('#s-error').getAttribute('role')]).toEqual(['status', null, 'alert']);
    expect(one('#s-error [aria-hidden="true"]').textContent!.trim()).toBe('Failed');
    expect(one('#s-error .sr-only').textContent!.trim()).toBe('Failed because');
    expect(one('#s-error').title).toBe('Failed because');
    expect(one('.kc-bar-status-line').contains(one('#s-error'))).toBe(true);
    expect(one('.kc-bar-status-below').contains(one('#s-busy'))).toBe(true);
    expect(one('.kc-bar-row').contains(one('#s-busy'))).toBe(false);
  });

  it('draws a text as text', () => {
    show({ status: [{ key: 'a', id: 's', kind: 'hint', place: 'below', text: '<img src=x>' }] });

    expect(element.querySelector('img')).toBeNull();
    expect(one('#s').textContent!.trim()).toBe('<img src=x>');
  });

  it.each(['line', 'stack'] as const)('lists the blocks with their mark and removes one by its key (%s)', (itemsLayout) => {
    show({
      itemsId: 'the-list',
      itemsLayout,
      items: [
        { key: '0', kind: 'speech', text: 'said', remove: { label: 'Remove spoken 1', text: 'Remove' } },
        { key: '1', kind: 'pasted', text: 'copied', label: 'Pasted', remove: { label: 'Remove pasted 1', text: 'Remove' } },
      ],
    });
    const rows = [...element.querySelectorAll('#the-list li')];

    expect(rows.map((row) => row.classList.contains('kc-bar-item-pasted'))).toEqual([false, true]);
    expect(rows[1].textContent).toContain('Pasted');
    rows[1].querySelector<HTMLButtonElement>('[aria-label="Remove pasted 1"]')!.click();
    expect(fixture.componentInstance.commands).toEqual([{ kind: 'remove', key: '1' }]);
  });

  it('draws a short text of its own in the row', () => {
    show({ status: [{ key: 'a', id: 's-row', kind: 'error', place: 'row', text: 'No', detail: 'No, because', wraps: true }] });

    expect(one('#s-row').parentElement!.classList.contains('kc-bar-row')).toBe(true);
    expect([one('#s-row').getAttribute('role'), one('#s-row').classList.contains('kc-bar-flag-wraps')]).toEqual(['alert', true]);
    expect(one('#s-row .sr-only').textContent!.trim()).toBe('No, because');
  });

  it('lists files as tags under the row with their size', () => {
    show({ itemsLayout: 'below', itemsId: 'files', itemsLabel: 'Attached', items: [{ key: '0', kind: 'file', text: 'a.pdf', note: '2 KB', remove: { label: 'Remove a.pdf', text: 'Remove' } }] });

    expect(one('.kc-bar-row').contains(one('#files'))).toBe(false);
    expect([one('#files').getAttribute('aria-label'), one('#files').textContent!.replace(/\s+/g, ' ').trim()]).toEqual(['Attached', 'a.pdf2 KB']);
    one('[aria-label="Remove a.pdf"]').click();
    expect(fixture.componentInstance.commands).toEqual([{ kind: 'remove', key: '0' }]);
  });

  it('draws what takes the place of the field, with what can be done', () => {
    show({ replace: { id: 'row', textId: 'hint', text: 'Signed out', title: 'Signed out', actions: [{ key: 'sign-in', id: 'go', icon: 'sign-in', label: 'Sign in', place: 'field', tone: 'attention' }] } });

    expect([one('#row #hint').getAttribute('role'), one('#hint').textContent]).toEqual(['status', 'Signed out']);
    one('#row #go').click();
    expect(fixture.componentInstance.commands).toEqual([{ kind: 'button', key: 'sign-in' }]);
    show({ replace: null });
    expect(element.querySelector('#row')).toBeNull();
  });

  it('sets label, placeholder and length on the field and takes back what is no longer given', () => {
    show({ field: { label: 'Ask', placeholder: 'Ask me', maxLength: 9 } });
    expect([field().getAttribute('aria-label'), field().getAttribute('placeholder'), field().maxLength]).toEqual(['Ask', 'Ask me', 9]);

    show({ field: { placeholder: '' } });
    expect([field().getAttribute('placeholder'), field().getAttribute('aria-label'), field().getAttribute('maxlength')]).toEqual(['', null, null]);
  });
});
