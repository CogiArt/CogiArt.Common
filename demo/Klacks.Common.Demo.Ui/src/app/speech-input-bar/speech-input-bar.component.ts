// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A small input bar of the demo that shows how an app uses the library's headless speech input: it provides its own
 * SpeechInputController, draws the field, the two buttons, the level and the texts itself, and puts every recognised text into the
 * field. The field is a multi-line textarea (Enter and Shift+Enter stay new lines). The talk-mode button is the controller's press
 * (on a computer it switches the talk mode; then holding the space bar in the field talks, via kcHoldToTalk), the record button its
 * toggle (start, and a second click sends). A text that came back without the correction it asked for is marked and explained.
 * The bar asks the status again whenever the speech settings change. While the local speech service does not answer it shows the
 * library's hint, which offers the model choice (the demo's opener scrolls to the speech settings card), in place of the message.
 * It also plays the app's role for the voice (the root SpeechOutputController): "Demo answer" calls prepare in its click handler and
 * then streams a fixed answer of three sentences as begin, three text events and end, so the voice reads it sentence by sentence
 * when spoken replies are on; the speaker button is the stored switch for spoken replies (muted/setMuted); the stop button ends
 * the voice while it speaks; a mark shows while the microphone listens during an answer (speech interruption).
 * @param text - The content of the field
 * @param lastText - The last recognised text; null before the first one
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import {
  KcHoldToTalkDirective,
  KcSpeechLocalUnreachableHintComponent,
  SpeechInputController,
  SpeechOutputController,
  SpeechSettingsRevisionService,
} from '@klacks/common/speech';
import { DEMO_ANSWER_KEYS, DEMO_SPEECH_PHASE_KEYS } from './speech-input-bar.constants';

@Component({
  selector: 'demo-speech-input-bar',
  imports: [TranslateModule, KcHoldToTalkDirective, KcSpeechLocalUnreachableHintComponent],
  providers: [SpeechInputController],
  templateUrl: './speech-input-bar.component.html',
  styleUrl: './speech-input-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechInputBarComponent {
  protected readonly speech = inject(SpeechInputController);
  protected readonly voice = inject(SpeechOutputController);
  protected readonly muteErrorKey = signal<string | null>(null);
  protected readonly phaseKeys = DEMO_SPEECH_PHASE_KEYS;
  protected readonly text = signal('');
  protected readonly lastText = signal<string | null>(null);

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
    this.speech.transcripts.pipe(takeUntilDestroyed()).subscribe((speech) => {
      this.lastText.set(speech.text);
      const current = this.text().trim();
      this.text.set(current === '' ? speech.text : `${current} ${speech.text}`);
    });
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
