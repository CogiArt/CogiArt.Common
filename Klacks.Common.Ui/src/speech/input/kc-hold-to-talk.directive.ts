// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Holding the space bar talks, on the text field of an app's input bar (SpeechInputController talk, endTalk and cancel), a one-line
 * input or a multi-line textarea. While it is active, pressing the key in the empty field or anywhere on the page where no other
 * element uses the key starts at once; in a field with text the first press types its space as always (at the caret, replacing a
 * selection), and only holding it for a moment takes exactly that space back (the replaced selection comes back, selected) and
 * starts; when the text changed otherwise meanwhile, it is left as it is. Enter and Shift+Enter are never touched, and a key
 * pressed during an IME composition is ignored. Letting the key go ends the talking, and so does
 * leaving the window, because the release is not seen then. Another key pressed meanwhile means typing, so nothing starts; the
 * repeats of a held key never type or scroll. Esc pressed while talking cancels, wherever the focus is.
 * @param kcHoldToTalk - Holding the key talks at the moment
 * @param talkStart - The owner holds the key to talk
 * @param talkEnd - The owner let the key go
 * @param talkCancel - Esc was pressed while the key was held
 * @param textRestored - The text of the field without the space the first press typed
 */
import { Directive, ElementRef, inject, input, OnDestroy, output } from '@angular/core';
import { TalkKey } from '../shared/speech-input.constants';

@Directive({
  selector: 'input[kcHoldToTalk], textarea[kcHoldToTalk]',
  host: {
    '(document:keydown)': 'onKeyDown($event)',
    '(document:keyup)': 'onKeyUp($event)',
    '(window:blur)': 'release()',
  },
})
export class KcHoldToTalkDirective implements OnDestroy {
  readonly kcHoldToTalk = input.required<boolean>();
  readonly talkStart = output<void>();
  readonly talkEnd = output<void>();
  readonly talkCancel = output<void>();
  readonly textRestored = output<string>();

  private readonly field = inject<ElementRef<HTMLInputElement | HTMLTextAreaElement>>(ElementRef).nativeElement;
  private timer: ReturnType<typeof setTimeout> | null = null;
  private talking = false;

  ngOnDestroy(): void {
    this.clearTimer();
  }

  protected onKeyDown(event: KeyboardEvent): void {
    if (event.key !== TalkKey.KEY) {
      this.clearTimer();
      if (this.talking && event.key === TalkKey.CANCEL_KEY) this.talkCancel.emit();
      return;
    }
    if (this.talking || (event.repeat && this.timer !== null)) {
      event.preventDefault();
      return;
    }
    if (!this.kcHoldToTalk() || event.repeat || event.defaultPrevented || event.isComposing || this.hasModifier(event)) return;
    if (event.target !== this.field) {
      if (this.usesKeyItself(event.target)) return;
      event.preventDefault();
      this.start();
    } else if (this.field.value === '') {
      event.preventDefault();
      this.start();
    } else {
      this.startWhenHeld();
    }
  }

  protected onKeyUp(event: KeyboardEvent): void {
    if (event.key === TalkKey.KEY) this.release();
  }

  protected release(): void {
    this.clearTimer();
    if (!this.talking) return;
    this.talking = false;
    this.talkEnd.emit();
  }

  private startWhenHeld(): void {
    const { value, selectionStart, selectionEnd } = this.field;
    const start = selectionStart ?? value.length;
    const end = selectionEnd ?? start;
    const typed = value.slice(0, start) + TalkKey.KEY + value.slice(end);
    this.clearTimer();
    this.timer = setTimeout(() => {
      this.timer = null;
      if (!this.kcHoldToTalk()) return;
      if (this.field.value === typed) {
        this.field.setRangeText(value.slice(start, end), start, start + TalkKey.KEY.length);
        this.field.setSelectionRange(start, end);
        this.textRestored.emit(value);
      }
      this.start();
    }, TalkKey.HOLD_MS);
  }

  private start(): void {
    this.talking = true;
    this.talkStart.emit();
  }

  private hasModifier(event: KeyboardEvent): boolean {
    return event.ctrlKey || event.altKey || event.metaKey || event.shiftKey;
  }

  private usesKeyItself(target: EventTarget | null): boolean {
    return !(target instanceof Element) || target.closest(TalkKey.OWN_USE_SELECTOR) !== null;
  }

  private clearTimer(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
  }
}
