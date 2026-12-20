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
import { HoldToTalkController } from './hold-to-talk.controller';

@Directive({
  selector: 'input[kcHoldToTalk], textarea[kcHoldToTalk]',
  host: {
    '(document:keydown)': 'controller.onKeyDown($event)',
    '(document:keyup)': 'controller.onKeyUp($event)',
    '(window:blur)': 'controller.release()',
  },
})
export class KcHoldToTalkDirective implements OnDestroy {
  readonly kcHoldToTalk = input.required<boolean>();
  readonly talkStart = output<void>();
  readonly talkEnd = output<void>();
  readonly talkCancel = output<void>();
  readonly textRestored = output<string>();

  protected readonly controller = new HoldToTalkController(
    inject<ElementRef<HTMLInputElement | HTMLTextAreaElement>>(ElementRef).nativeElement,
    {
      start: () => this.talkStart.emit(),
      end: () => this.talkEnd.emit(),
      cancel: () => this.talkCancel.emit(),
      restored: (text) => this.textRestored.emit(text),
    },
    () => this.kcHoldToTalk(),
  );

  ngOnDestroy(): void {
    this.controller.destroy();
  }
}
