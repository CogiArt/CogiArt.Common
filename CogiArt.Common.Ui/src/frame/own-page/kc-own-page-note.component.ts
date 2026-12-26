// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says inside a frame around several apps that something is changed on the app's own page, and leads there in a window of its own.
 * What needs a key, a provider, a model or a connection is refused inside the frame, so a card shows this instead of its controls.
 * Without a known address of the app only the sentence stands there.
 * @param page - The page to open at the app's own address
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { safeWebAddress } from '../../core/web-address/safe-web-address.helper';
import { KC_FRAME_OUTSIDE } from '../outside/kc-frame-outside.token';

@Component({
  selector: 'kc-own-page-note',
  imports: [TranslateModule],
  template: `
    <p class="kc-own-page-note">
      {{ 'frame.own-page-note' | translate }}
      @if (address(); as href) {
        <a [href]="href" target="_blank" rel="noopener noreferrer">{{ 'frame.own-page-open' | translate }}</a>
      }
    </p>
  `,
  styleUrl: './kc-own-page-note.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOwnPageNoteComponent {
  readonly page = input('/settings');

  private readonly origin = safeWebAddress(inject(KC_FRAME_OUTSIDE, { optional: true })?.ownAddress ?? null);
  protected readonly address = computed(() => (this.origin === null ? null : this.origin + this.page()));
}
