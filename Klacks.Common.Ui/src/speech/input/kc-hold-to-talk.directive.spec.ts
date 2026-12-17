// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TalkKey } from '../shared/speech-input.constants';
import { KcHoldToTalkDirective } from './kc-hold-to-talk.directive';

@Component({
  imports: [KcHoldToTalkDirective],
  template: `
    <input
      id="field"
      [kcHoldToTalk]="active()"
      (talkStart)="log.push('start')"
      (talkEnd)="log.push('end')"
      (talkCancel)="log.push('cancel')"
      (textRestored)="log.push('restored:' + $event)"
    />
    <button type="button" id="other">x</button>
    <p id="page">text</p>
  `,
})
class HostComponent {
  readonly active = signal(true);
  readonly log: string[] = [];
}

describe('KcHoldToTalkDirective', () => {
  let fixture: ComponentFixture<HostComponent>;
  let field: HTMLInputElement;

  const key = (type: 'keydown' | 'keyup', target: Element = field, init: KeyboardEventInit = {}): KeyboardEvent => {
    const event = new KeyboardEvent(type, { key: ' ', bubbles: true, cancelable: true, ...init });
    target.dispatchEvent(event);
    return event;
  };
  const element = (id: string): Element => (fixture.nativeElement as HTMLElement).querySelector(`#${id}`) as Element;
  const log = (): string[] => fixture.componentInstance.log;

  beforeEach(() => {
    vi.useFakeTimers();
    fixture = TestBed.createComponent(HostComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    field = element('field') as HTMLInputElement;
  });

  afterEach(() => {
    document.body.classList.remove('modal-open');
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('talks at once in the empty field, without typing, and ends when the key is let go', () => {
    expect(key('keydown').defaultPrevented).toBe(true);
    expect(key('keydown', field, { repeat: true }).defaultPrevented).toBe(true);
    expect(log()).toEqual(['start']);

    key('keyup');
    key('keyup');
    expect(log()).toEqual(['start', 'end']);
  });

  it('types a space in a field with text when the key is only tapped', () => {
    field.value = 'Hallo';

    expect(key('keydown').defaultPrevented).toBe(false);
    key('keyup');
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(log()).toEqual([]);
  });

  it('takes the typed space back and talks when the key is held in a field with text', () => {
    field.value = 'Hallo';
    key('keydown');
    field.value = 'Hallo ';
    expect(key('keydown', field, { repeat: true }).defaultPrevented).toBe(true);
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(field.value).toBe('Hallo');
    expect(log()).toEqual(['restored:Hallo', 'start']);
  });

  it('counts as typing when another key follows before the hold is long enough', () => {
    field.value = 'Hallo';
    key('keydown');
    key('keydown', field, { key: 'w' });
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(log()).toEqual([]);
  });

  it('talks from anywhere on the page, but leaves the key to a button and to an open dialog', () => {
    expect(key('keydown', element('other')).defaultPrevented).toBe(false);
    document.body.classList.add('modal-open');
    expect(key('keydown', element('page')).defaultPrevented).toBe(false);
    document.body.classList.remove('modal-open');
    expect(log()).toEqual([]);

    expect(key('keydown', element('page')).defaultPrevented).toBe(true);
    expect(log()).toEqual(['start']);
  });

  it('ends when the window loses the focus, because the release is not seen then', () => {
    key('keydown');
    globalThis.dispatchEvent(new Event('blur'));

    expect(log()).toEqual(['start', 'end']);
  });

  it('cancels with Esc from anywhere while talking, still swallows the held key, and ignores Esc otherwise', () => {
    key('keydown', element('page'), { key: 'Escape' });
    key('keydown', element('page'));
    key('keydown', element('page'), { key: 'Escape' });

    expect(key('keydown', element('page'), { repeat: true }).defaultPrevented).toBe(true);
    expect(log()).toEqual(['start', 'cancel']);
  });

  it('does nothing while it is not active or with a modifier key', () => {
    expect(key('keydown', field, { ctrlKey: true }).defaultPrevented).toBe(false);
    fixture.componentInstance.active.set(false);
    fixture.detectChanges();
    expect(key('keydown').defaultPrevented).toBe(false);

    expect(log()).toEqual([]);
  });
});

@Component({
  imports: [KcHoldToTalkDirective],
  template: `
    <textarea
      id="area"
      [kcHoldToTalk]="true"
      (talkStart)="log.push('start')"
      (talkEnd)="log.push('end')"
      (talkCancel)="log.push('cancel')"
      (textRestored)="log.push('restored:' + $event)"
    ></textarea>
  `,
})
class TextareaHostComponent {
  readonly log: string[] = [];
}

describe('KcHoldToTalkDirective on a textarea', () => {
  let fixture: ComponentFixture<TextareaHostComponent>;
  let area: HTMLTextAreaElement;

  const key = (type: 'keydown' | 'keyup', init: KeyboardEventInit = {}): KeyboardEvent => {
    const event = new KeyboardEvent(type, { key: ' ', bubbles: true, cancelable: true, ...init });
    area.dispatchEvent(event);
    return event;
  };
  const log = (): string[] => fixture.componentInstance.log;
  const typeSpace = (): void => {
    const start = area.selectionStart;
    area.setRangeText(' ', start, area.selectionEnd, 'end');
  };
  const place = (value: string, start: number, end: number = start): void => {
    area.value = value;
    area.focus();
    area.setSelectionRange(start, end);
  };

  beforeEach(() => {
    vi.useFakeTimers();
    fixture = TestBed.createComponent(TextareaHostComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    area = (fixture.nativeElement as HTMLElement).querySelector('#area') as HTMLTextAreaElement;
  });

  afterEach(() => {
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('talks at once in the empty textarea, without typing, and ends when the key is let go', () => {
    area.focus();

    expect(key('keydown').defaultPrevented).toBe(true);
    key('keyup');

    expect(log()).toEqual(['start', 'end']);
  });

  it('takes back exactly the space typed at a caret in the middle of several lines and puts the caret back', () => {
    place('erste Zeile\nzweite Zeile', 5);

    expect(key('keydown').defaultPrevented).toBe(false);
    typeSpace();
    expect(area.value).toBe('erste  Zeile\nzweite Zeile');
    key('keydown', { repeat: true });
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(area.value).toBe('erste Zeile\nzweite Zeile');
    expect([area.selectionStart, area.selectionEnd]).toEqual([5, 5]);
    expect(log()).toEqual(['restored:erste Zeile\nzweite Zeile', 'start']);
  });

  it('gives back the selected text the typed space replaced, with the selection, when the key is held', () => {
    place('Hallo Welt\nnoch was', 6, 10);

    key('keydown');
    typeSpace();
    expect(area.value).toBe('Hallo  \nnoch was');
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(area.value).toBe('Hallo Welt\nnoch was');
    expect([area.selectionStart, area.selectionEnd]).toEqual([6, 10]);
    expect(log()).toEqual(['restored:Hallo Welt\nnoch was', 'start']);
  });

  it('keeps a space tapped in the middle of the text', () => {
    place('Hallo\nWelt', 2);

    expect(key('keydown').defaultPrevented).toBe(false);
    typeSpace();
    key('keyup');
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(area.value).toBe('Ha llo\nWelt');
    expect(log()).toEqual([]);

    key('keydown');
    typeSpace();
    vi.advanceTimersByTime(TalkKey.HOLD_MS);
    expect(area.value).toBe('Ha llo\nWelt');
    expect(log()).toEqual(['restored:Ha llo\nWelt', 'start']);
  });

  it('never touches Enter or Shift+Enter: idle, while a hold is pending and while talking', () => {
    place('Hallo', 5);
    expect(key('keydown', { key: 'Enter' }).defaultPrevented).toBe(false);
    expect(key('keydown', { key: 'Enter', shiftKey: true }).defaultPrevented).toBe(false);

    key('keydown');
    typeSpace();
    expect(key('keydown', { key: 'Enter' }).defaultPrevented).toBe(false);
    vi.advanceTimersByTime(TalkKey.HOLD_MS);
    expect(log()).toEqual([]);

    place('', 0);
    key('keydown');
    expect(log()).toEqual(['start']);
    expect(key('keydown', { key: 'Enter' }).defaultPrevented).toBe(false);
    expect(key('keydown', { key: 'Enter', shiftKey: true }).defaultPrevented).toBe(false);
    expect(log()).toEqual(['start']);
  });

  it('ignores a space typed during an IME composition', () => {
    place('', 0);
    const composing = key('keydown', { isComposing: true });

    expect(composing.isComposing).toBe(true);
    expect(composing.defaultPrevented).toBe(false);
    expect(log()).toEqual([]);

    place('かな', 2);
    key('keydown', { isComposing: true });
    vi.advanceTimersByTime(TalkKey.HOLD_MS);
    expect(area.value).toBe('かな');
    expect(log()).toEqual([]);

    expect(key('keydown').defaultPrevented).toBe(false);
    typeSpace();
    vi.advanceTimersByTime(TalkKey.HOLD_MS);
    expect(area.value).toBe('かな');
    expect(log()).toEqual(['restored:かな', 'start']);
  });

  it('leaves text that changed otherwise during the hold as it is, and still talks', () => {
    place('Hallo', 5);

    key('keydown');
    typeSpace();
    area.value = 'Hallo Welt';
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(area.value).toBe('Hallo Welt');
    expect(log()).toEqual(['start']);
  });
});
