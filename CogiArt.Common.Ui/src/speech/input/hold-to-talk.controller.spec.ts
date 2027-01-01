// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TalkKey } from '../shared/speech-input.constants';
import { HoldToTalkController } from './hold-to-talk.controller';

describe('HoldToTalkController', () => {
  let field: HTMLInputElement;
  let area: HTMLTextAreaElement;
  let page: HTMLParagraphElement;
  let other: HTMLButtonElement;
  let enabled: boolean;
  let log: string[];
  let controller: HoldToTalkController;

  const build = (target: HTMLInputElement | HTMLTextAreaElement, restoreAlways?: () => boolean): HoldToTalkController =>
    new HoldToTalkController(
      target,
      {
        start: () => log.push('start'),
        end: () => log.push('end'),
        cancel: () => log.push('cancel'),
        restored: (text) => log.push('restored:' + text),
        beforeSpace: () => log.push('before'),
      },
      () => enabled,
      restoreAlways,
    );
  const key = (type: 'keydown' | 'keyup', target: Element = field, init: KeyboardEventInit = {}): KeyboardEvent => {
    const event = new KeyboardEvent(type, { key: ' ', bubbles: true, cancelable: true, ...init });
    Object.defineProperty(event, 'target', { value: target });
    if (type === 'keydown') controller.onKeyDown(event);
    else controller.onKeyUp(event);
    return event;
  };

  beforeEach(() => {
    vi.useFakeTimers();
    field = document.createElement('input');
    area = document.createElement('textarea');
    page = document.createElement('p');
    other = document.createElement('button');
    document.body.append(field, area, page, other);
    enabled = true;
    log = [];
    controller = build(field);
  });

  afterEach(() => {
    controller.destroy();
    document.body.replaceChildren();
    document.body.classList.remove('modal-open');
    vi.useRealTimers();
  });

  /** jsdom has no checkVisibility; a browser answers false for a field that is not rendered or is visibility: hidden. */
  const onScreen = (element: Element, shown: boolean): ReturnType<typeof vi.fn> => {
    const check = vi.fn(() => shown);
    Object.defineProperty(element, 'checkVisibility', { value: check });
    return check;
  };

  it('does not talk for a press on the page while the field is not on the screen, and leaves the key to the page', () => {
    onScreen(field, false);

    expect(key('keydown', page).defaultPrevented).toBe(false);
    expect(key('keydown', page, { repeat: true }).defaultPrevented).toBe(false);
    key('keyup', page);
    expect(log).toEqual([]);
  });

  it('talks for a press on the page while the field is on the screen, also asking about visibility', () => {
    const check = onScreen(field, true);

    expect(key('keydown', page).defaultPrevented).toBe(true);
    expect(check).toHaveBeenCalledWith({ visibilityProperty: true });
    expect(log).toEqual(['start']);
  });

  it('talks at once in the empty field, without typing, and ends when the key is let go', () => {
    expect(key('keydown').defaultPrevented).toBe(true);
    expect(controller.active()).toBe(true);
    expect(key('keydown', field, { repeat: true }).defaultPrevented).toBe(true);
    expect(log).toEqual(['start']);

    key('keyup');
    key('keyup');
    expect(controller.active()).toBe(false);
    expect(log).toEqual(['start', 'end']);
  });

  it('types a space in a field with text when the key is only tapped', () => {
    field.value = 'Hallo';

    expect(key('keydown').defaultPrevented).toBe(false);
    key('keyup');
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(log).toEqual(['before']);
  });

  it('takes the typed space back and talks only when the key is held in a field with text', () => {
    field.value = 'Hallo';
    key('keydown');
    field.value = 'Hallo ';
    expect(key('keydown', field, { repeat: true }).defaultPrevented).toBe(true);
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(field.value).toBe('Hallo');
    expect(log).toEqual(['before', 'restored:Hallo', 'start']);
  });

  it('gives back a replaced selection, selected, in a textarea', () => {
    controller = build(area);
    area.value = 'Hallo Welt\nnoch was';
    area.focus();
    area.setSelectionRange(6, 10);

    key('keydown', area);
    area.setRangeText(' ', 6, 10, 'end');
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(area.value).toBe('Hallo Welt\nnoch was');
    expect([area.selectionStart, area.selectionEnd]).toEqual([6, 10]);
    expect(log).toEqual(['before', 'restored:Hallo Welt\nnoch was', 'start']);
  });

  it('leaves text that changed otherwise during the hold as it is, and still talks', () => {
    field.value = 'Hallo';
    key('keydown');
    field.value = 'Hallo Welt';
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(field.value).toBe('Hallo Welt');
    expect(log).toEqual(['before', 'start']);
  });

  it('leaves a changed field alone by default and says so explicitly', () => {
    field.value = 'Hallo';
    key('keydown');
    field.value = 'Hallo Welt';
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(field.value).toBe('Hallo Welt');
    expect(log).not.toContain('restored:Hallo');
  });

  it('restores the text from before the space even when the field changed, when it always restores', () => {
    controller = build(field, () => true);
    field.value = 'Hallo';
    field.setSelectionRange(1, 3);
    key('keydown');
    field.value = 'Hallo Welt';
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(field.value).toBe('Hallo');
    expect([field.selectionStart, field.selectionEnd]).toEqual([1, 3]);
    expect(log).toEqual(['before', 'restored:Hallo', 'start']);
  });

  it('does not restore when always is chosen but talking is disabled at the end of the hold', () => {
    controller = build(field, () => true);
    field.value = 'Hallo';
    key('keydown');
    field.value = 'Hallo Welt';
    enabled = false;
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(field.value).toBe('Hallo Welt');
    expect(log).toEqual(['before']);
  });

  it('counts as typing when another key follows before the hold is long enough', () => {
    field.value = 'Hallo';
    key('keydown');
    key('keydown', field, { key: 'w' });
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(log).toEqual(['before']);
  });

  it('talks from anywhere on the page, but leaves the key to a button and to an open dialog', () => {
    expect(key('keydown', other).defaultPrevented).toBe(false);
    document.body.classList.add('modal-open');
    expect(key('keydown', page).defaultPrevented).toBe(false);
    document.body.classList.remove('modal-open');
    expect(log).toEqual([]);

    expect(key('keydown', page).defaultPrevented).toBe(true);
    expect(log).toEqual(['start']);
  });

  it('ends when the window loses the focus', () => {
    key('keydown');
    controller.release();

    expect(log).toEqual(['start', 'end']);
  });

  it('cancels with Esc while talking, still swallows the held key, and ignores Esc otherwise', () => {
    key('keydown', page, { key: 'Escape' });
    key('keydown', page);
    key('keydown', page, { key: 'Escape' });

    expect(key('keydown', page, { repeat: true }).defaultPrevented).toBe(true);
    expect(log).toEqual(['start', 'cancel']);
  });

  it('ignores a key pressed during an IME composition', () => {
    const composing = key('keydown', field, { isComposing: true });
    expect(composing.defaultPrevented).toBe(false);

    field.value = 'かな';
    key('keydown', field, { isComposing: true });
    vi.advanceTimersByTime(TalkKey.HOLD_MS);

    expect(field.value).toBe('かな');
    expect(log).toEqual([]);
  });

  it('does nothing while it is disabled or with a modifier key', () => {
    expect(key('keydown', field, { ctrlKey: true }).defaultPrevented).toBe(false);
    enabled = false;
    expect(key('keydown').defaultPrevented).toBe(false);

    expect(log).toEqual([]);
  });
});
