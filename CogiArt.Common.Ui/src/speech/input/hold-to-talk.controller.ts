// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Plain-class logic of holding the space bar to talk on a text field (one-line input or textarea), shared by the kcHoldToTalk
 * directive and the bar field directive. While enabled, pressing the key in the empty field or anywhere on the page where no other
 * element uses the key starts at once; in a field with text the first press types its space as always and only holding it for a moment
 * takes exactly that space back (a replaced selection comes back, selected) and starts. A press anywhere else on the page talks only
 * while the field is on the screen; a field that is not rendered or is hidden leaves the key to the page. Letting the key go or leaving the window ends,
 * Esc while talking cancels, another key meanwhile means typing, repeats never type, and a key during an IME composition is ignored.
 * @param field - The text field the key is held on
 * @param callbacks - start (talking began), end (key let go), cancel (Esc), restored (text without the taken-back space) and the
 * optional beforeSpace (called on the press in a field with text, before its space is typed)
 * @param enabled - Whether holding the key talks at the moment
 * @param restoreAlways - Whether the text from before the space comes back even when the field no longer holds exactly what the typed
 * space produced; by default only that exact state is restored and any other field is left alone
 */
import { HoldToTalkCallbacks } from './hold-to-talk-callbacks.interface';
import { TalkKey } from '../shared/speech-input.constants';

export class HoldToTalkController {
  private timer: ReturnType<typeof setTimeout> | null = null;
  private talking = false;

  constructor(
    private readonly field: HTMLInputElement | HTMLTextAreaElement,
    private readonly callbacks: HoldToTalkCallbacks,
    private readonly enabled: () => boolean,
    private readonly restoreAlways: () => boolean = () => false,
  ) {}

  active(): boolean {
    return this.talking;
  }

  destroy(): void {
    this.clearTimer();
  }

  onKeyDown(event: KeyboardEvent): void {
    if (event.key !== TalkKey.KEY) {
      this.clearTimer();
      if (this.talking && event.key === TalkKey.CANCEL_KEY) this.callbacks.cancel();
      return;
    }
    if (this.talking || (event.repeat && this.timer !== null)) {
      event.preventDefault();
      return;
    }
    if (!this.enabled() || event.repeat || event.defaultPrevented || event.isComposing || this.hasModifier(event)) return;
    if (event.target !== this.field) {
      if (!this.onScreen() || this.usesKeyItself(event.target)) return;
      event.preventDefault();
      this.start();
    } else if (this.field.value === '') {
      event.preventDefault();
      this.start();
    } else {
      this.startWhenHeld();
    }
  }

  onKeyUp(event: KeyboardEvent): void {
    if (event.key === TalkKey.KEY) this.release();
  }

  release(): void {
    this.clearTimer();
    if (!this.talking) return;
    this.talking = false;
    this.callbacks.end();
  }

  private startWhenHeld(): void {
    const { value, selectionStart, selectionEnd } = this.field;
    const start = selectionStart ?? value.length;
    const end = selectionEnd ?? start;
    const typed = value.slice(0, start) + TalkKey.KEY + value.slice(end);
    this.clearTimer();
    this.callbacks.beforeSpace?.();
    this.timer = setTimeout(() => {
      this.timer = null;
      if (!this.enabled()) return;
      if (this.field.value === typed) {
        this.field.setRangeText(value.slice(start, end), start, start + TalkKey.KEY.length);
        this.field.setSelectionRange(start, end);
        this.callbacks.restored(value);
      } else if (this.restoreAlways()) {
        this.field.value = value;
        this.field.setSelectionRange(start, end);
        this.callbacks.restored(value);
      }
      this.start();
    }, TalkKey.HOLD_MS);
  }

  private start(): void {
    this.talking = true;
    this.callbacks.start();
  }

  private hasModifier(event: KeyboardEvent): boolean {
    return event.ctrlKey || event.altKey || event.metaKey || event.shiftKey;
  }

  /** A browser without checkVisibility keeps the old behaviour. */
  private onScreen(): boolean {
    return this.field.checkVisibility?.({ visibilityProperty: true }) ?? true;
  }

  private usesKeyItself(target: EventTarget | null): boolean {
    return !(target instanceof Element) || target.closest(TalkKey.OWN_USE_SELECTOR) !== null;
  }

  private clearTimer(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
  }
}
