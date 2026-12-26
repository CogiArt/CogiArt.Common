// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one bar a frame draws for the app in front: a kc-bar with its field, showing what that app reports and telling it what is
 * done. It keeps no text of its own: the field holds what the app's field holds, so each app keeps what was typed into it, and a
 * pasted text is taken apart or marked as foreign here exactly as in the app. It calls no server.
 * @param state - What the app in front reports; null draws no bar
 * @param asked - What the app in front is asked to do
 */
import { ChangeDetectionStrategy, Component, effect, ElementRef, input, output, untracked, viewChild } from '@angular/core';
import { KcBarDockComponent } from '../../bar/dock/kc-bar-dock.component';
import { KcBarDockContentDirective } from '../../bar/dock/kc-bar-dock-content.directive';
import { KcBarFieldDirective } from '../../bar/field/kc-bar-field.directive';
import { KcBarComponent } from '../../bar/kc-bar.component';
import { KcFrameBarCommand, KcFrameBarState } from '../../bar/remote/kc-frame-bar.interface';
import { kcRemoteSpeech } from './kc-remote-speech';

@Component({
  selector: 'kc-outer-bar',
  imports: [KcBarDockComponent, KcBarDockContentDirective, KcBarComponent, KcBarFieldDirective],
  templateUrl: './kc-outer-bar.component.html',
  styleUrl: './kc-outer-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOuterBarComponent {
  readonly state = input<KcFrameBarState | null, object | null>(null, { transform: (reported) => reported as KcFrameBarState | null });
  readonly asked = output<KcFrameBarCommand>();

  private readonly field = viewChild(KcBarFieldDirective);
  protected readonly speech = kcRemoteSpeech(this.state, (type) => {
    // Dictated words go where the caret is, so the app learns it before it records.
    const field = this.field();
    if (field !== undefined && (type === 'microphone' || type === 'talk')) this.changed(this.element().nativeElement, field.runs());
    this.asked.emit({ type });
  });
  private readonly element = viewChild.required<ElementRef<HTMLTextAreaElement>>('text');

  constructor() {
    effect(() => {
      const state = this.state();
      const field = this.field();
      if (state === null || field === undefined) return;
      untracked(() => field.mirror(state.runs));
    });
  }

  protected changed(element: HTMLTextAreaElement, runs: KcFrameBarState['runs']): void {
    this.asked.emit({ type: 'draft', runs, start: element.selectionStart, end: element.selectionEnd });
  }
}
