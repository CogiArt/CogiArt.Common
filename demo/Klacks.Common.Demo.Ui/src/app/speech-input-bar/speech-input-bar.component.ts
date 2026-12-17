// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A small input bar of the demo that shows how an app uses the library's headless speech input: it provides its own
 * SpeechInputController, draws the field, the two buttons, the level and the texts itself, and puts every recognised text into the
 * field. The talk-mode button is the controller's press (on a computer it switches the talk mode; then holding the space bar in the
 * field talks, via kcHoldToTalk), the record button its toggle (start, and a second click sends). A text that came back without the
 * correction it asked for is marked and explained. The bar asks the status again whenever the speech settings change.
 * @param text - The content of the field
 * @param lastText - The last recognised text; null before the first one
 */
import { ChangeDetectionStrategy, Component, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { KcHoldToTalkDirective, SpeechInputController, SpeechSettingsRevisionService } from '@klacks/common/speech';
import { DEMO_SPEECH_PHASE_KEYS } from './speech-input-bar.constants';

@Component({
  selector: 'demo-speech-input-bar',
  imports: [TranslateModule, KcHoldToTalkDirective],
  providers: [SpeechInputController],
  templateUrl: './speech-input-bar.component.html',
  styleUrl: './speech-input-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechInputBarComponent {
  protected readonly speech = inject(SpeechInputController);
  protected readonly phaseKeys = DEMO_SPEECH_PHASE_KEYS;
  protected readonly text = signal('');
  protected readonly lastText = signal<string | null>(null);

  private readonly revision = inject(SpeechSettingsRevisionService).revision;

  constructor() {
    effect(() => {
      this.revision();
      untracked(() => this.speech.refresh());
    });
    this.speech.transcripts.pipe(takeUntilDestroyed()).subscribe((speech) => {
      this.lastText.set(speech.text);
      const current = this.text().trim();
      this.text.set(current === '' ? speech.text : `${current} ${speech.text}`);
    });
  }

  protected onInput(event: Event): void {
    this.text.set((event.target as HTMLInputElement).value);
  }
}
