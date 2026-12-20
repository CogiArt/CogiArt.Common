// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tags every change of the app's text field with an origin: only text that arrives through a matching typed input event is Typed,
 * everything else (paste, drop, unknown or mismatching input, programmatic writes) is Foreign and stays in the field (keeping mode).
 * @param kcBarField - The app's current text of the field; a change no event explains is a programmatic write
 * @param kcBarForeign - What happens to foreign text; only 'keep' is built, the text stays in the field
 * @param typedChange - The field text after a change the person really typed
 */
import { Directive, effect, ElementRef, inject, input, output } from '@angular/core';
import { KcBarOrigin } from '../provenance/kc-bar-origin.constants';
import { KcBarOrigin as KcBarOriginType } from '../provenance/kc-bar-origin.type';
import { KcBarRun } from '../provenance/kc-bar-run.interface';
import { KcBarRunTracker } from '../provenance/kc-bar-run-tracker';
import { CompositionState } from '../provenance/composition-state.interface';
import { compositionValue, isTypedChange, isTypedInput, splitInsertion } from '../provenance/typed-input.helper';
import { COMPOSITION_EVENT_INPUT_TYPES } from '../provenance/typed-input.constants';
import { KcBarForeignMode } from './kc-bar-foreign-mode.type';

@Directive({
  selector: 'input[kcBarField], textarea[kcBarField]',
  host: {
    '(beforeinput)': 'onBeforeInput($event)',
    '(input)': 'onInput($event)',
    '(compositionstart)': 'onCompositionStart()',
    '(compositionend)': 'onCompositionEnd($event)',
    '(paste)': 'onForeignEvent()',
    '(drop)': 'onForeignEvent()',
  },
})
export class KcBarFieldDirective {
  readonly kcBarField = input.required<string>();
  readonly kcBarForeign = input<KcBarForeignMode>('keep');
  readonly typedChange = output<string>();

  private readonly field = inject<ElementRef<HTMLInputElement | HTMLTextAreaElement>>(ElementRef).nativeElement;
  private readonly tracker = new KcBarRunTracker();
  private pendingInputType: string | null = null;
  private composition: CompositionState | null = null;

  constructor() {
    effect(() => this.syncProgrammatic(this.kcBarField()));
  }

  runs(): readonly KcBarRun[] {
    return this.tracker.runs();
  }

  protected onBeforeInput(event: Event): void {
    const inputType = (event as InputEvent).inputType ?? '';
    this.pendingInputType = isTypedInput(inputType) ? inputType : null;
  }

  protected onForeignEvent(): void {
    this.pendingInputType = null;
    this.composition = null;
  }

  protected onCompositionStart(): void {
    const text = this.tracker.text();
    this.composition = {
      before: text.slice(0, this.field.selectionStart ?? text.length),
      after: text.slice(this.field.selectionEnd ?? text.length),
    };
  }

  protected onCompositionEnd(event: Event): void {
    const composition = this.composition;
    this.composition = null;
    if (composition === null || this.field.value === this.tracker.text()) {
      return;
    }

    this.applyComposition(composition, (event as CompositionEvent).data ?? '');
  }

  protected onInput(event: Event): void {
    const inputEvent = event as InputEvent;
    const inputType = inputEvent.inputType ?? '';
    const typedEvent = this.pendingInputType !== null && this.pendingInputType === inputType && isTypedInput(inputType);
    this.pendingInputType = null;

    if (typedEvent && this.composition !== null && COMPOSITION_EVENT_INPUT_TYPES.has(inputType)) {
      this.applyComposition(this.composition, inputEvent.data ?? '');
      return;
    }

    const previous = this.tracker.text();
    const inserted = splitInsertion(previous, this.field.value).inserted;
    const typed = typedEvent && isTypedChange(inputType, inputEvent.data ?? null, inserted);
    this.applyChange(previous, this.field.value, typed ? KcBarOrigin.TYPED : KcBarOrigin.FOREIGN);
    if (typed) {
      this.typedChange.emit(this.tracker.text());
    }
  }

  private applyComposition(composition: CompositionState, compositionText: string): void {
    const expected = compositionValue(composition, compositionText);
    this.applyChange(this.tracker.text(), expected, KcBarOrigin.TYPED);
    if (this.field.value !== expected) {
      this.composition = null;
      this.applyChange(expected, this.field.value, KcBarOrigin.FOREIGN);
    }
    this.typedChange.emit(this.tracker.text());
  }

  private syncProgrammatic(text: string): void {
    const previous = this.tracker.text();
    if (text !== previous) {
      this.applyChange(previous, text, KcBarOrigin.FOREIGN);
    }
  }

  private applyChange(previous: string, next: string, origin: KcBarOriginType): void {
    const change = splitInsertion(previous, next);
    this.tracker.replace(change.before.length, previous.length - change.after.length, change.inserted, origin);
  }
}
