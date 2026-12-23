// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The way from a read-only card to the same page at the source of the shared settings. In the shell it is a button that opens
 * the source's section there; in a browser it is a link to the address of the connection. The name comes from the connection,
 * and only without one from the shell. Without a source to lead to, nothing is shown.
 * @param page - The page to open there
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcShellBridgeService } from '../shell/kc-shell-bridge.service';
import {
  KC_SECTION_OPEN_PAGE_PARAM,
  KC_SECTION_OPEN_PATH,
  KC_SECTION_OPEN_ROLE_PARAM,
  KC_SECTION_OPEN_TOP_PARAM,
} from '../shell/kc-shell.constants';
import { kcSourcePlace } from '../shell/kc-source-place.helper';
import { safeWebAddress } from '../web-address/safe-web-address.helper';
import { KcLinkedSourceService } from './kc-linked-source.service';

@Component({
  selector: 'kc-linked-source-link',
  imports: [TranslateModule],
  template: `@if (place(); as place) {
      <button type="button" class="btn btn-secondary kc-linked-source-open" (click)="open(place.role)">
        {{ 'common.linked-open' | translate: { name: place.name } }}
      </button>
    } @else if (address(); as address) {
      <a class="btn btn-secondary kc-linked-source-open" [href]="address" target="_blank" rel="noopener noreferrer">
        {{ 'common.linked-open' | translate: { name: connection()!.name } }}
      </a>
    }`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLinkedSourceLinkComponent {
  private readonly bridge = inject(KcShellBridgeService);
  protected readonly connection = inject(KcLinkedSourceService).source;

  readonly page = input<'settings' | 'profile'>('settings');

  protected readonly place = computed(() =>
    this.bridge.listening() ? kcSourcePlace(this.bridge.roles(), this.connection()?.name ?? null, this.bridge.hasHouse()) : null,
  );
  protected readonly address = computed(() => (this.bridge.listening() ? null : safeWebAddress(this.connection()?.address ?? null)));

  protected open(role: string): void {
    this.bridge.navigate(
      `${KC_SECTION_OPEN_PATH}?${KC_SECTION_OPEN_ROLE_PARAM}=${role}&${KC_SECTION_OPEN_PAGE_PARAM}=${this.page()}&${KC_SECTION_OPEN_TOP_PARAM}=0`,
    );
  }
}
