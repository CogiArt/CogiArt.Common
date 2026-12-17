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
