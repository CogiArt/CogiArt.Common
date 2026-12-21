// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { inputEvent } from '../testing/input-events.testing';
import { KcBarFieldDirective } from './kc-bar-field.directive';

const LINE_HEIGHT = 20;
const BORDER = 1;
const PADDING = 4;
const MAX_ROWS = 3;

@Component({
  selector: 'kc-growth-host',
  imports: [KcBarFieldDirective],
  template: `
    <textarea id="grows" rows="1" kcBarGrow [kcBarMaxRows]="maxRows()" [kcBarField]="text()" [value]="text()" (typedChange)="text.set($event)"></textarea>
    <textarea id="plain" rows="1" [kcBarField]="plain()" [value]="plain()"></textarea>
  `,
})
class GrowthHostComponent {
  readonly text = signal('');
  readonly plain = signal('');
  readonly maxRows = signal(MAX_ROWS);
}

describe('KcBarFieldDirective auto-grow', () => {
  const setup = () => {
    TestBed.configureTestingModule({ imports: [GrowthHostComponent] });
    const fixture = TestBed.createComponent(GrowthHostComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    const grows = document.getElementById('grows') as HTMLTextAreaElement;
    const plain = document.getElementById('plain') as HTMLTextAreaElement;
    for (const field of [grows, plain]) {
      field.style.lineHeight = `${LINE_HEIGHT}px`;
      field.style.paddingTop = `${PADDING}px`;
      field.style.paddingBottom = `${PADDING}px`;
      field.style.borderTop = `${BORDER}px solid`;
      field.style.borderBottom = `${BORDER}px solid`;
    }
    const lines = (field: HTMLTextAreaElement, count: number) => {
      Object.defineProperty(field, 'scrollHeight', { configurable: true, get: () => count * LINE_HEIGHT + 2 * PADDING });
    };
    const type = (field: HTMLTextAreaElement, value: string) => {
      field.value = value;
      field.dispatchEvent(inputEvent('insertText', 'x'));
      fixture.detectChanges();
    };
    return { fixture, host: fixture.componentInstance, grows, plain, lines, type };
  };

  afterEach(() => {
    document.body.replaceChildren();
    TestBed.resetTestingModule();
  });

  it('sets the height to the content while typing, border included', () => {
    const { grows, lines, type } = setup();
    lines(grows, 2);

    type(grows, 'a\nb');

    expect(grows.style.height).toBe(`${2 * LINE_HEIGHT + 2 * PADDING + 2 * BORDER}px`);
    expect(grows.style.overflowY).toBe('hidden');
  });

  it('stops at the maximum number of rows and scrolls from there', () => {
    const { grows, lines, type } = setup();
    lines(grows, 8);

    type(grows, 'a\nb\nc\nd\ne\nf\ng\nh');

    expect(grows.style.height).toBe(`${MAX_ROWS * LINE_HEIGHT + 2 * PADDING + 2 * BORDER}px`);
    expect(grows.style.overflowY).toBe('auto');
  });

  it('shrinks again when the app clears the text', () => {
    const { host, fixture, grows, lines, type } = setup();
    lines(grows, 3);
    type(grows, 'a\nb\nc');
    host.text.set('a\nb\nc');
    fixture.detectChanges();
    lines(grows, 1);

    host.text.set('');
    fixture.detectChanges();

    expect(grows.style.height).toBe(`${LINE_HEIGHT + 2 * PADDING + 2 * BORDER}px`);
  });

  it('has no resize handle', () => {
    const { grows, lines, type } = setup();
    lines(grows, 1);
    type(grows, 'a');

    expect(grows.style.getPropertyValue('resize')).toBe('none');
  });

  it('leaves a field without kcBarGrow untouched', () => {
    const { plain, lines, type } = setup();
    lines(plain, 4);

    type(plain, 'a\nb\nc\nd');

    expect(plain.style.height).toBe('');
    expect(plain.style.getPropertyValue('resize')).toBe('');
  });

  it('never sets the text of the field', () => {
    const { grows, lines, type } = setup();
    lines(grows, 2);

    type(grows, 'a\nb');

    expect(grows.value).toBe('a\nb');
  });

  it('keeps the height of a field that is not laid out (no content height)', () => {
    const { grows, type } = setup();
    Object.defineProperty(grows, 'scrollHeight', { configurable: true, get: () => 0 });

    type(grows, 'a');

    expect(grows.style.height).toBe('');
  });
});
