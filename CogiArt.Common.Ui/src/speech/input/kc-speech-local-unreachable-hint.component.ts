// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The hint of an app's input bar why the microphone does not work: the speech recognition does not answer, and typing still does. It
 * never switches anything itself; with the app's KC_SPEECH_SETTINGS_OPENER it offers a button that opens the speech settings, without it
 * the hint is text only. kc-bar shows it only after a press on the microphone, and the sentence and the button always together.
 * The same hint says that speech input needs the permission of the owner (a shared cloud service), and leads to the settings.
 * @param consent - True shows that text instead (default false)
 * @param noLocalService - True says that there is no local service and leads to the settings (default false)
 * @param singleLine - True draws the hint as a line, the button beside the sentence (full text also in its title; default false, a
 *   paragraph)
 */
import { booleanAttribute, ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KC_SPEECH_SETTINGS_OPENER } from '../../core';
import { LocalUnreachableKeys, SpeechConsentKeys, SpeechErrorKeys } from '../shared/speech-error-keys.constants';

@Component({
  selector: 'kc-speech-local-unreachable-hint',
  imports: [TranslateModule],
  template: `
    @if (singleLine()) {
      <span class="kc-speech-unreachable-line">
        <span class="kc-speech-unreachable-text" role="status" [attr.title]="textKey() | translate">{{ textKey() | translate }}</span>
        @if (openSettings; as open) {
          <button
            type="button"
            class="btn btn-sm btn-link kc-speech-local-unreachable-choose"
            [attr.title]="textKey() | translate"
            (click)="open()"
          >
            {{ chooseKey() | translate }}
          </button>
        }
      </span>
    } @else {
      <p class="kc-speech-local-unreachable" role="status">
        {{ textKey() | translate }}
        @if (openSettings; as open) {
          <button type="button" class="btn btn-sm btn-link kc-speech-local-unreachable-choose" (click)="open()">
            {{ chooseKey() | translate }}
          </button>
        }
      </p>
    }
  `,
  styleUrl: './kc-speech-local-unreachable-hint.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcSpeechLocalUnreachableHintComponent {
  readonly singleLine = input(false, { transform: booleanAttribute });
  protected readonly openSettings = inject(KC_SPEECH_SETTINGS_OPENER, { optional: true });
  readonly consent = input(false, { transform: booleanAttribute });
  readonly noLocalService = input(false, { transform: booleanAttribute });
  protected readonly textKey = computed(() => {
    if (this.consent()) return SpeechConsentKeys.NEEDED;
    return this.noLocalService() ? SpeechErrorKeys.NO_LOCAL_SERVICE : SpeechErrorKeys.LOCAL_UNREACHABLE;
  });
  protected readonly chooseKey = computed(() => (this.consent() ? SpeechConsentKeys.OPEN : LocalUnreachableKeys.CHOOSE_MODEL));
}
