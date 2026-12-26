// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says inside a frame around several apps that something is changed on the app's own page, and leads there in a window of its own.
 * What needs a key, a provider, a model or a connection is refused inside the frame, so a card shows this instead of its controls.
 * Without a known address of the app only the sentence stands there.
 * @param page - The page to open at the app's own address
 * @param address - The link; null until the server named its address
 */
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { catchError, map, of } from 'rxjs';
import { KcLinkedSignInRoutes } from '../../auth/linked-sign-in/kc-linked-sign-in.constants';
import { KC_API_BASE } from '../../core/kc-tokens';
import { safeWebAddress } from '../../core/web-address/safe-web-address.helper';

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
  styles: `
    .kc-own-page-note {
      margin: var(--spaceMd) 0 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOwnPageNoteComponent {
  readonly page = input('/settings');

  private readonly origin = toSignal(
    inject(HttpClient)
      .get<{ readonly returnOrigin?: string | null }>(inject(KC_API_BASE) + KcLinkedSignInRoutes.SOURCE_NAME)
      .pipe(
        map((source) => safeWebAddress(source.returnOrigin ?? null)),
        catchError(() => of(null)),
      ),
    { initialValue: null },
  );
  protected readonly address = computed(() => {
    const origin = this.origin();
    return origin === null ? null : origin + this.page();
  });
}
