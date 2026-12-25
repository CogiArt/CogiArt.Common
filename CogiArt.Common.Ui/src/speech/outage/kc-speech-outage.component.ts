// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one message at the top of the speech section (kc-speech-outage) while speech input, reading aloud or both do not work
 * because the speech service is not ready. What the cards would each say stands folded below; the cards only point here.
 * @param headlineKey - i18n key of the sentence naming what does not work; null while both work
 * @param reasons - i18n keys of the reasons, without repeats
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { SpeechOutageService } from './speech-outage.service';

const BOTH_KEY = 'speech.outage.both';
const INPUT_KEY = 'speech.outage.input';
const OUTPUT_KEY = 'speech.outage.output';

@Component({
  selector: 'kc-speech-outage',
  imports: [TranslateModule],
  templateUrl: './kc-speech-outage.component.html',
  styleUrl: './kc-speech-outage.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcSpeechOutageComponent {
  private readonly outage = inject(SpeechOutageService);

  protected readonly headlineKey = computed(() => {
    const input = this.outage.input().length > 0;
    const output = this.outage.output().length > 0;
    if (input && output) return BOTH_KEY;
    if (input) return INPUT_KEY;
    return output ? OUTPUT_KEY : null;
  });
  protected readonly reasons = computed(() => [...new Set([...this.outage.input(), ...this.outage.output()])]);

  constructor() {
    inject(DestroyRef).onDestroy(this.outage.attach());
  }
}
