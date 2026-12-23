// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The hint an app's input bar shows while SpeechInputController.localUnreachable() is true: the local speech service on the computer
 * running the app does not answer, and a cloud model can be chosen in the speech settings. It never switches anything itself; with
 * the app's KC_SPEECH_SETTINGS_OPENER it offers a "Choose model" button that calls it, without it the hint is text only.
 * The same hint says that speech input needs the permission of the owner (a shared cloud service), and leads to the settings.
 * @param consent - True shows that text instead (default false)
 * @param noLocalService - True says that there is no local service and leads to the settings (default false)
 * @param singleLine - True draws the hint as one line that never wraps: the text is shortened with an ellipsis (full text in its title),
 *   the button stays whole (default false, a paragraph)
 * @param compact - True shows only the button of that line; the text stays for screen readers and in the button's title. A bar
 *   up to the width it has in the client shell shows only the button by itself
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
      <span class="kc-speech-unreachable-line" [class.kc-speech-unreachable-actionable]="openSettings !== null">
        <span class="kc-speech-unreachable-text" role="status" [class.sr-only]="compact()" [attr.title]="textKey() | translate">{{ textKey() | translate }}</span>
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
  readonly compact = input(false, { transform: booleanAttribute });
  protected readonly openSettings = inject(KC_SPEECH_SETTINGS_OPENER, { optional: true });
  readonly consent = input(false, { transform: booleanAttribute });
  readonly noLocalService = input(false, { transform: booleanAttribute });
  protected readonly textKey = computed(() => {
    if (this.consent()) return SpeechConsentKeys.NEEDED;
    return this.noLocalService() ? SpeechErrorKeys.NO_LOCAL_SERVICE : SpeechErrorKeys.LOCAL_UNREACHABLE;
  });
  protected readonly chooseKey = computed(() => (this.consent() ? SpeechConsentKeys.OPEN : LocalUnreachableKeys.CHOOSE_MODEL));
}
