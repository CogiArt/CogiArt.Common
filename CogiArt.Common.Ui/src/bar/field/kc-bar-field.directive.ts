// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tags every change of the app's text field with an origin: only text that arrives through a matching typed input event is Typed,
 * everything else (paste, drop, unknown or mismatching input, programmatic writes) is Foreign. In keeping mode foreign text stays in the
 * field; in diverting mode it is cancelled, the field is rewritten to the text after it and the insertion is handed out. The directive
 * never writes the app's text: an app write is announced with adopt() and only tagged, a restore is announced with textRestored.
 * It marks its element with the class kc-bar-field, which the bar frame styles as the pill field.
 * @param kcBarField - The app's current text of the field; a change no event explains is a programmatic write
 * @param kcBarForeign - What happens to foreign text: 'keep' leaves it in the field, 'divert' cancels it
 * @param typedChange - The field text after a change the person really typed
 * @param textChange - The whole field text and its origin runs after every change that arose in the field (typed, paste, drop, divert, any input event), Foreign ones included; never for a write of the app, which already holds that text. It lets an app keep its text signal in sync without treating foreign text as typed; typedChange stays typed-only
 * @param foreignDiverted - The owner's words before, the foreign text and the words after it, once diverted, with the origin runs of the words before and after (a pending programmatic write counts as Foreign first; a part the runs cannot reproduce is one Foreign run)
 * @param sendRequested - Enter was pressed without Shift, Ctrl, Alt or Meta outside an input-method composition; the event's default is prevented. A repeating (held) Enter never sends. After the window gained the focus or text was taken over, and until Enter has been let go once, a press sends on its release, and only if it did not repeat in between
 * @param textRestored - The text the app is asked to write back after the space of a hold-to-talk was taken back
 * @param kcBarTalk - Whether holding the space bar talks at the moment (the bar frame sets it from the speech state); off by default
 * @param kcBarGrow - True lets the field grow with its content up to kcBarMaxRows lines and then scroll, without a resize handle (default false, the field is left as it is); it only sets height and overflow, never the text
 * @param kcBarMaxRows - The number of lines at which a growing field stops growing (default 6)
 * @param kcBarRestore - What a taken-back space restores: 'exact' (default) only a field still holding exactly the typed space, 'always' the text from before the space whatever the field holds now
 * @param talkStart - Holding the key began to talk
 * @param talkEnd - The key was let go or the window lost the focus
 * @param talkCancel - Esc was pressed while talking
 * awaitEnterRelease arms the same wait without any text: an Enter pressed from now on sends on its release.
 * takeOver appends runs handed over from elsewhere with their origins and overwrites nothing; release removes a sent text the field
 * still starts with and leaves any other field alone. Both write the field themselves and emit textChange, so the app keeps its text.
 * Why a send waits for the release after the window gained the focus (the shell shows a bar before it commits a hand-over) or a take over: an Enter that is still held from the sending bar can reach this field as a first
 * keydown that does not say it repeats (the browser derives that flag partly from the key events it has seen itself).
 * Hold-to-talk runs through a HoldToTalkController the directive owns; a taken-back space restores the text through textRestored and the
 * runs from the snapshot taken before that space was typed, so dictated or foreign text never turns into Typed.
 * An adopt() or a restore is valid for one pass only: the next pass of the field's binding, a focus, a blur or a submission expires it. Before a submission
 * or a restore the runs are reconciled with the real field value; whatever the field shows beyond the runs counts as Foreign.
 */
import { afterRenderEffect, booleanAttribute, Directive, effect, ElementRef, inject, input, OnDestroy, output, signal, untracked } from '@angular/core';
import { HoldToTalkController } from '../../speech/input/hold-to-talk.controller';
import { KcBarOrigin } from '../provenance/kc-bar-origin.constants';
import { KcBarOrigin as KcBarOriginType } from '../provenance/kc-bar-origin.type';
import { KcBarRun } from '../provenance/kc-bar-run.interface';
import { KcBarRunTracker } from '../provenance/kc-bar-run-tracker';
import { runsText, sliceRuns } from '../provenance/kc-bar-run-text.helper';
import { CompositionState } from '../provenance/composition-state.interface';
import { compositionValue, isTypedChange, isTypedInput, splitInsertion } from '../provenance/typed-input.helper';
import { CapturedSelection } from '../provenance/captured-selection.interface';
import { editFromSelection } from '../provenance/selection-edit.helper';
import { COMPOSITION_EVENT_INPUT_TYPES } from '../provenance/typed-input.constants';
import { isCompositionKey } from '../kc-bar-composition-key.helper';
import { divertRuns } from '../provenance/kc-bar-divert-runs.helper';
import { TextInsertion } from '../provenance/text-insertion.interface';
import { KcBarForeignInsertion } from './kc-bar-foreign-insertion.interface';
import { KcBarTextChange } from './kc-bar-text-change.interface';
import { KcBarForeignMode } from './kc-bar-foreign-mode.type';
import { KcBarRestore } from './kc-bar-restore.constants';
import { KcBarRestoreMode } from './kc-bar-restore-mode.type';
import { DIVERT_MODE, GROW_MAX_ROWS, SEND_KEY, TEXT_PLAIN } from './kc-bar-field.constants';
import { KcBarFieldGrowth } from './kc-bar-field-growth';

@Directive({
  selector: 'input[kcBarField], textarea[kcBarField]',
  host: {
    class: 'kc-bar-field',
    '(beforeinput)': 'onBeforeInput($event)',
    '(input)': 'onInput($event)',
    '(focus)': 'clearAnnouncements()',
    '(blur)': 'onBlur()',
    '(compositionstart)': 'onCompositionStart()',
    '(compositionend)': 'onCompositionEnd($event)',
    '(paste)': 'onPaste($event)',
    '(drop)': 'onDrop($event)',
    '(keydown)': 'onKeyDown($event)',
    '(keyup)': 'onKeyUp($event)',
    '(document:keydown)': 'talk.onKeyDown($event)',
    '(document:keyup)': 'talk.onKeyUp($event)',
    '(window:blur)': 'talk.release()',
    '(window:focus)': 'awaitRelease()',
  },
})
export class KcBarFieldDirective implements OnDestroy {
  readonly kcBarField = input.required<string>();
  readonly kcBarForeign = input<KcBarForeignMode>('keep');
  readonly typedChange = output<string>();
  readonly textChange = output<KcBarTextChange>();
  readonly foreignDiverted = output<KcBarForeignInsertion>();
  readonly kcBarTalk = input<boolean>(false);
  readonly kcBarRestore = input<KcBarRestoreMode>(KcBarRestore.EXACT);
  readonly kcBarGrow = input(false, { transform: booleanAttribute });
  readonly kcBarMaxRows = input(GROW_MAX_ROWS);
  readonly talkStart = output<void>();
  readonly talkEnd = output<void>();
  readonly talkCancel = output<void>();
  readonly textRestored = output<string>();
  /** The person changed the text in a bar drawn elsewhere for this field, see kcBarRemote. */
  readonly remoteInput = output<void>();
  readonly sendRequested = output<void>();

  private readonly field = inject<ElementRef<HTMLInputElement | HTMLTextAreaElement>>(ElementRef).nativeElement;
  private readonly tracker = new KcBarRunTracker();
  protected readonly talk = new HoldToTalkController(
    this.field,
    {
      start: () => this.talkStart.emit(),
      end: () => this.talkEnd.emit(),
      cancel: () => this.talkCancel.emit(),
      restored: () => this.restoreBeforeSpace(),
      beforeSpace: () => this.snapshotBeforeSpace(),
    },
    () => this.kcBarTalk(),
    () => this.kcBarRestore() === KcBarRestore.ALWAYS,
  );
  private readonly growth = new KcBarFieldGrowth(this.field, () => this.kcBarGrow(), () => this.kcBarMaxRows());
  private pendingInputType: string | null = null;
  private pendingSelection: CapturedSelection = { start: null, end: null };
  private composition: CompositionState | null = null;
  private announced: { expected: string; origin: KcBarOriginType } | null = null;
  private spaceSnapshot: readonly KcBarRun[] | null = null;
  private restoring: readonly KcBarRun[] | null = null;
  private sendOnRelease = false;
  private sendPressed = false;
  private readonly announcementEpoch = signal(0);

  constructor() {
    afterRenderEffect(() => {
      this.kcBarField();
      this.kcBarGrow();
      this.kcBarMaxRows();
      this.growth.resize();
    });
    effect(() => {
      const text = this.kcBarField();
      this.announcementEpoch();
      untracked(() => {
        this.syncProgrammatic(text);
        this.clearAnnouncements();
      });
    });
  }

  ngOnDestroy(): void {
    this.talk.destroy();
  }

  runs(): readonly KcBarRun[] {
    return this.tracker.runs();
  }

  focus(): void {
    this.field.focus();
  }

  adopt(expectedText: string, origin: KcBarOriginType): void {
    this.announced = { expected: expectedText, origin };
    this.announcementEpoch.update((epoch) => epoch + 1);
  }

  takeSubmission(): readonly KcBarRun[] {
    this.reconcileWithField();
    this.clearAnnouncements();
    return this.tracker.runs();
  }

  takeOver(runs: readonly KcBarRun[]): void {
    this.reconcileWithField();
    this.clearAnnouncements();
    this.writeRuns([...this.tracker.runs(), ...runs]);
    this.awaitRelease();
  }

  /** Makes the field hold exactly these runs, as a bar drawn elsewhere has them, with the caret where it is there. */
  mirror(runs: readonly KcBarRun[], start?: number, end?: number): void {
    this.reconcileWithField();
    const same = (other: readonly KcBarRun[]) => other.length === runs.length && other.every((run, index) => run.origin === runs[index].origin && run.text === runs[index].text);
    if (!same(this.tracker.runs())) {
      this.clearAnnouncements();
      this.writeRuns(runs);
    }
    if (start !== undefined) this.field.setSelectionRange(start, end ?? start);
  }

  release(sent: readonly KcBarRun[]): void {
    this.reconcileWithField();
    this.clearAnnouncements();
    const text = this.tracker.text();
    const released = runsText(sent);
    if (released !== '' && text.startsWith(released)) {
      this.writeRuns(sliceRuns(this.tracker.runs(), released.length, text.length));
    }
  }

  private writeRuns(runs: readonly KcBarRun[]): void {
    this.tracker.restore(runs);
    this.field.value = this.tracker.text();
    this.reconcileWithField();
    this.growth.resize();
    this.emitTextChange();
  }

  snapshotBeforeSpace(): void {
    this.spaceSnapshot = this.tracker.snapshot();
  }

  restoreBeforeSpace(): void {
    const snapshot = this.spaceSnapshot;
    if (snapshot === null) {
      return;
    }

    this.reconcileWithField();
    const text = runsText(snapshot);
    if (text === this.tracker.text()) {
      this.tracker.restore(snapshot);
    } else {
      this.restoring = snapshot;
      this.announcementEpoch.update((epoch) => epoch + 1);
    }
    this.textRestored.emit(text);
  }

  protected onBeforeInput(event: Event): void {
    const inputEvent = event as InputEvent;
    const inputType = inputEvent.inputType ?? '';
    if (isTypedInput(inputType)) {
      this.pendingInputType = inputType;
      this.pendingSelection = { start: this.field.selectionStart, end: this.field.selectionEnd };
      return;
    }

    this.pendingInputType = null;
    if (this.diverting()) {
      this.divertEvent(event, inputEvent.data ?? inputEvent.dataTransfer?.getData(TEXT_PLAIN) ?? '');
    }
  }

  protected onKeyDown(keyEvent: Event): void {
    const event = keyEvent as KeyboardEvent;
    if (event.key !== SEND_KEY || event.shiftKey || event.ctrlKey || event.altKey || event.metaKey) {
      return;
    }

    if (isCompositionKey(event)) {
      return;
    }

    event.preventDefault();
    if (event.repeat) {
      this.sendPressed = false;
    } else if (this.sendOnRelease) {
      this.sendPressed = true;
    } else {
      this.sendRequested.emit();
    }
  }

  protected onKeyUp(keyEvent: Event): void {
    if ((keyEvent as KeyboardEvent).key !== SEND_KEY) {
      return;
    }

    const pressed = this.sendPressed;
    this.sendOnRelease = false;
    this.sendPressed = false;
    if (pressed) {
      this.sendRequested.emit();
    }
  }

  awaitEnterRelease(): void {
    this.awaitRelease();
  }

  protected awaitRelease(): void {
    this.sendOnRelease = true;
    this.sendPressed = false;
  }

  protected onBlur(): void {
    this.sendPressed = false;
    this.clearAnnouncements();
  }

  protected onPaste(event: Event): void {
    this.takeForeignEvent(event, (event as ClipboardEvent).clipboardData?.getData(TEXT_PLAIN) ?? '');
  }

  protected onDrop(event: Event): void {
    this.takeForeignEvent(event, (event as DragEvent).dataTransfer?.getData(TEXT_PLAIN) ?? '');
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
    this.growth.resize();
    const inputEvent = event as InputEvent;
    const inputType = inputEvent.inputType ?? '';
    const typedEvent = this.pendingInputType !== null && this.pendingInputType === inputType && isTypedInput(inputType);
    this.pendingInputType = null;

    if (typedEvent && this.composition !== null && COMPOSITION_EVENT_INPUT_TYPES.has(inputType)) {
      this.applyComposition(this.composition, inputEvent.data ?? '');
      return;
    }

    const previous = this.tracker.text();
    const next = this.field.value;
    if (typedEvent && this.applyTypedEdit(inputType, inputEvent.data ?? null, previous, next)) {
      this.emitTyped();
      return;
    }

    this.takeForeign(previous);
  }

  private applyTypedEdit(inputType: string, data: string | null, previous: string, next: string): boolean {
    const selection = this.pendingSelection;
    if (selection.start === null || selection.end === null) {
      const inserted = splitInsertion(previous, next).inserted;
      if (!isTypedChange(inputType, data, inserted)) {
        return false;
      }
      this.applyChange(next, KcBarOrigin.TYPED);
      return true;
    }

    const edit = editFromSelection(previous, next, selection, inputType);
    if (edit !== null && isTypedChange(inputType, data, edit.inserted)) {
      this.clearAnnouncements();
      this.tracker.replace(edit.start, edit.end, edit.inserted, KcBarOrigin.TYPED);
      return true;
    }

    if (edit === null && splitInsertion(previous, next).inserted.length === 0 && isTypedChange(inputType, data, '')) {
      this.applyChange(next, KcBarOrigin.FOREIGN);
      return true;
    }

    return false;
  }

  private applyComposition(composition: CompositionState, compositionText: string): void {
    const expected = compositionValue(composition, compositionText);
    this.applyChange(expected, KcBarOrigin.TYPED);
    if (this.field.value === expected) {
      this.emitTyped();
      return;
    }

    this.composition = null;
    if (!this.takeForeign(expected)) {
      this.typedChange.emit(this.tracker.text());
    }
  }

  private syncProgrammatic(text: string): void {
    const previous = this.tracker.text();
    if (text === previous) {
      return;
    }

    const announced = this.announced;
    const restoring = this.restoring;
    if (restoring !== null && text === runsText(restoring)) {
      this.clearAnnouncements();
      this.tracker.restore(restoring);
      return;
    }

    const matches = announced !== null && announced.expected === text;
    this.applyChange(text, matches ? announced.origin : KcBarOrigin.FOREIGN);
  }

  private diverting(): boolean {
    return this.kcBarForeign() === DIVERT_MODE;
  }

  private takeForeignEvent(event: Event, text: string): void {
    if (this.diverting()) {
      this.divertEvent(event, text);
      return;
    }

    this.pendingInputType = null;
    this.composition = null;
  }

  private divertEvent(event: Event, text: string): void {
    event.preventDefault();
    if (text.trim().length === 0) {
      return;
    }

    this.pendingInputType = null;
    this.composition = null;
    this.reconcileWithField();
    const current = this.tracker.text();
    const start = this.field.selectionStart ?? current.length;
    this.divert({ before: current.slice(0, start), inserted: text, after: current.slice(start) });
  }

  private takeForeign(known: string): boolean {
    const change = splitInsertion(known, this.field.value);
    if (!this.diverting() || change.inserted.length === 0) {
      this.applyChange(this.field.value, KcBarOrigin.FOREIGN);
      this.emitTextChange();
      return false;
    }

    this.divert(change);
    return true;
  }

  private divert(insertion: TextInsertion): void {
    this.clearAnnouncements();
    const parts = divertRuns(this.tracker.runs(), insertion.before, insertion.after);
    this.tracker.replace(0, this.tracker.text().length - insertion.after.length, '', KcBarOrigin.FOREIGN);
    this.field.value = insertion.after;
    this.emitTextChange();
    this.foreignDiverted.emit({ ...insertion, ...parts });
  }

  private emitTyped(): void {
    this.typedChange.emit(this.tracker.text());
    this.emitTextChange();
  }

  private emitTextChange(): void {
    this.textChange.emit({ text: this.tracker.text(), runs: this.tracker.runs() });
  }

  protected clearAnnouncements(): void {
    this.announced = null;
    this.restoring = null;
  }

  private reconcileWithField(): void {
    if (this.field.value !== this.tracker.text()) {
      this.applyChange(this.field.value, KcBarOrigin.FOREIGN);
    }
  }

  private applyChange(next: string, origin: KcBarOriginType): void {
    this.clearAnnouncements();
    this.tracker.replaceByComparison(next, origin);
  }
}
