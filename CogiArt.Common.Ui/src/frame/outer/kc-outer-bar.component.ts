// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one bar a frame draws for the app in front: a kc-bar with its field, showing what that app reports and telling it what is
 * done. It keeps no text of its own: the field holds what the app's field holds, so each app keeps what was typed into it, and a
 * pasted text is taken apart or marked as foreign here exactly as in the app. It calls no server.
 * @param state - What the app in front reports; null draws no bar
 * @param asked - What the app in front is asked to do
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, afterRenderEffect, Component, DestroyRef, effect, ElementRef, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { KcBarDockSpaceService } from '../../bar/dock/kc-bar-dock-space.service';
import { KcBarDockComponent } from '../../bar/dock/kc-bar-dock.component';
import { KcBarDockContentDirective } from '../../bar/dock/kc-bar-dock-content.directive';
import { KcBarFieldDirective } from '../../bar/field/kc-bar-field.directive';
import { KcBarForeignInsertion } from '../../bar/field/kc-bar-foreign-insertion.interface';
import { KcBarComponent } from '../../bar/kc-bar.component';
import { KcFrameBarCommand, KcFrameBarState } from '../../bar/remote/kc-frame-bar.interface';
import { kcRemoteSpeech } from './kc-remote-speech';

const KC_OUTER_BAR_HEIGHT = '--kcOuterBarHeight';

@Component({
  selector: 'kc-outer-bar',
  imports: [KcBarDockComponent, KcBarDockContentDirective, KcBarComponent, KcBarFieldDirective],
  templateUrl: './kc-outer-bar.component.html',
  styleUrl: './kc-outer-bar.component.scss',
  host: { '(dragover)': 'onDragOver($event)', '(dragleave)': 'onDragLeave($event)', '(drop)': 'onDrop($event)', '[class.kc-outer-bar-dragging]': 'dragging()' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOuterBarComponent {
  readonly state = input<KcFrameBarState | null, object | null>(null, { transform: (reported) => reported as KcFrameBarState | null });
  /** Which app the state is from; each has a field of its own. */
  readonly app = input('');
  /** Whether the chat window is shown; null where the app in front has none, and then there is no button for it. */
  readonly conversation = input<boolean | null>(null);
  readonly conversationToggled = output<void>();
  readonly asked = output<KcFrameBarCommand>();

  private readonly field = viewChild(KcBarFieldDirective);
  private readonly element = viewChild<ElementRef<HTMLTextAreaElement>>('text');
  private readonly document = inject(DOCUMENT);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  /** A file the app takes is being dragged over the bar. */
  protected readonly dragging = signal(false);
  /** The field an input method is composing in. */
  protected readonly composing = signal<HTMLTextAreaElement | null>(null);
  /** The number of the last change told to the app, and the field it was made in. */
  private sent: { field: KcBarFieldDirective | null; seq: number } = { field: null, seq: 0 };
  private seq = 0;
  private mirroring = false;
  /** The field the person sent from, until the cursor is back in it. */
  private sentFrom: { field: KcBarFieldDirective; disabled: boolean } | null = null;
  protected readonly speech = kcRemoteSpeech(this.state, (type) => {
    // Dictated words go where the caret is, so the app learns it before it records.
    const field = this.field();
    const element = this.element()?.nativeElement;
    if (field !== undefined && element !== undefined && (type === 'microphone' || type === 'talk')) this.changed(element, field.runs());
    this.asked.emit({ type });
  });
  constructor() {
    // The apps run in their own instances, so the room this bar takes reaches them as a property of the page.
    const page = inject(DOCUMENT).documentElement.style;
    const height = inject(KcBarDockSpaceService).height;
    effect(() => {
      const taken = this.state() === null ? null : height();
      if (taken === null) page.removeProperty(KC_OUTER_BAR_HEIGHT);
      else page.setProperty(KC_OUTER_BAR_HEIGHT, `${taken}px`);
    });
    inject(DestroyRef).onDestroy(() => page.removeProperty(KC_OUTER_BAR_HEIGHT));
    effect(() => {
      const state = this.state();
      const field = this.field();
      // An input method owns the field while it composes, and an answer older than the field's last change would take keys back.
      const composing = this.composing();
      if (state === null || field === undefined || (composing !== null && composing === this.element()?.nativeElement) || (field === this.sent.field && state.seen < this.sent.seq)) return;
      untracked(() => {
        this.mirroring = true;
        field.mirror(state.runs);
        this.mirroring = false;
      });
    });
    afterRenderEffect(() => {
      const disabled = this.state()?.disabled === true;
      const field = this.field();
      untracked(() => this.returnCursor(field, disabled));
    });
  }

  protected changed(element: HTMLTextAreaElement, runs: KcFrameBarState['runs']): void {
    if (this.mirroring) return;
    this.asked.emit({ type: 'draft', seq: this.next(), runs, start: element.selectionStart, end: element.selectionEnd });
  }

  protected foreign(insertion: KcBarForeignInsertion): void {
    this.asked.emit({ type: 'foreign', seq: this.next(), insertion });
  }

  protected submit(runs: KcFrameBarState['runs']): void {
    const field = this.field();
    if (field !== undefined) this.sentFrom = { field, disabled: false };
    this.asked.emit({ type: 'submit', seq: this.next(), runs });
  }

  protected modifiedEnter(event: Event): void {
    const state = this.state();
    const field = this.field();
    if (field === undefined || state?.content.field?.modifierSends !== true) return;
    event.preventDefault();
    if (state.canSend && !state.busy) this.submit(field.takeSubmission());
  }

  protected onDragOver(event: DragEvent): void {
    if (!this.carriesFiles(event)) return;
    // Otherwise a dropped file would replace the page; the app's own drop area does not reach this bar.
    event.preventDefault();
    if (event.dataTransfer) event.dataTransfer.dropEffect = this.takesFiles(event) ? 'copy' : 'none';
    this.dragging.set(this.takesFiles(event));
  }

  /** Moving from one part of the bar to another leaves it too, as far as the event goes. */
  protected onDragLeave(event: DragEvent): void {
    const to = event.relatedTarget;
    if (!(to instanceof Node) || !this.host.contains(to)) this.dragging.set(false);
  }

  protected onDrop(event: DragEvent): void {
    this.dragging.set(false);
    if (!this.carriesFiles(event)) return;
    event.preventDefault();
    const files = [...(event.dataTransfer?.files ?? [])];
    if (this.takesFiles(event) && files.length > 0) this.asked.emit({ type: 'files', files });
  }

  private carriesFiles(event: DragEvent): boolean {
    return event.dataTransfer?.types.includes('Files') === true;
  }

  /** As the app's own drop area: a drag that carries text too is not taken as files. */
  private takesFiles(event: DragEvent): boolean {
    return this.state()?.content.field?.acceptsFiles === true && event.dataTransfer?.types.includes('text/plain') === false;
  }
  private next(): number {
    this.sent = { field: this.field() ?? null, seq: ++this.seq };
    return this.seq;
  }

  private returnCursor(field: KcBarFieldDirective | undefined, disabled: boolean): void {
    const sent = this.sentFrom;
    if (sent === null) return;
    if (sent.field !== field) this.sentFrom = null;
    else if (disabled) sent.disabled = true;
    else if (sent.disabled) {
      this.sentFrom = null;
      const active = this.document.activeElement;
      if (active === null || active === this.document.body) field.focus();
    }
  }
}
