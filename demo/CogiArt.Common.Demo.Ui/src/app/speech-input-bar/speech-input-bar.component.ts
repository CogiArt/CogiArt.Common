// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A small input bar of the demo that shows how an app uses the library's bar: it provides its own SpeechInputController and puts the
 * library's kc-bar (role write) around a textarea that carries kcBarField. A recognised text arrives through the bar's dictated output;
 * the demo writes it into its field and announces the write with adopt(expectedText, origin), so the library tags it Dictated.
 * Holding the space bar in the field talks (the bar's holdToTalk is bound to kcBarTalk), Enter sends, Shift+Enter is a new line; a sent
 * text is shown with the origin of each run. The bar asks the status again whenever the speech settings change. It also plays the
 * app's role for the voice (the root SpeechOutputController): "Demo answer" calls prepare in its click handler and then streams a
 * fixed answer of three sentences as begin, three text events and end, so the voice reads it sentence by sentence when spoken replies
 * are on; the speaker button is the stored switch for spoken replies (muted/setMuted); the stop button ends the voice while it speaks;
 * a mark shows while the microphone listens during an answer (speech interruption).
 * @param text - The content of the field
 * @param sent - The runs of the last sent text; null before the first send
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import {
  KcBarComponent,
  KcBarDictation,
  KcBarFieldDirective,
  KcBarRole,
  KcBarRun,
  KcBarSubmission,
} from '@cogiart/common/bar';
import { SpeechInputController, SpeechOutputController, SpeechSettingsRevisionService } from '@cogiart/common/speech';
import { DEMO_ANSWER_KEYS } from './speech-input-bar.constants';

@Component({
  selector: 'demo-speech-input-bar',
  imports: [TranslateModule, KcBarComponent, KcBarFieldDirective],
  providers: [SpeechInputController],
  templateUrl: './speech-input-bar.component.html',
  styleUrl: './speech-input-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechInputBarComponent {
  protected readonly speech = inject(SpeechInputController);
  protected readonly voice = inject(SpeechOutputController);
  protected readonly muteErrorKey = signal<string | null>(null);
  protected readonly role = KcBarRole.WRITE;
  protected readonly text = signal('');
  protected readonly sent = signal<readonly KcBarRun[] | null>(null);

  private readonly field = viewChild(KcBarFieldDirective);
  private readonly revision = inject(SpeechSettingsRevisionService).revision;
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    effect(() => {
      this.revision();
      untracked(() => {
        this.speech.refresh();
        this.voice.refresh();
      });
    });
  }

  protected onDictated(dictation: KcBarDictation): void {
    const current = this.text().trim();
    const next = current === '' ? dictation.text : `${current} ${dictation.text}`;
    this.field()?.adopt(next, dictation.origin);
    this.text.set(next);
  }

  protected onSubmitted(submission: KcBarSubmission): void {
    this.sent.set(submission.runs);
    this.text.set('');
  }

  protected playDemoAnswer(): void {
    this.voice.prepare();
    this.voice.answer({ kind: 'begin' });
    for (const key of DEMO_ANSWER_KEYS) this.voice.answer({ kind: 'text', text: `${this.translate.instant(key) as string} ` });
    this.voice.answer({ kind: 'end' });
  }

  protected toggleMuted(): void {
    this.muteErrorKey.set(null);
    this.voice
      .setMuted(!this.voice.muted())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => this.muteErrorKey.set(result.errorKey));
  }

  protected onInput(event: Event): void {
    this.text.set((event.target as HTMLTextAreaElement).value);
  }
}
