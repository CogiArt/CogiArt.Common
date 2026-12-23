// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The button on a read-only card that opens the same page at the linked source in the shell. Outside the shell, or without the
 * source among its apps, nothing is shown. The name comes from the shell.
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
import { KcShellRoleNames } from '../shell/kc-shell-message.constants';

@Component({
  selector: 'kc-linked-source-link',
  imports: [TranslateModule],
  template: `@if (name(); as name) {
    <button type="button" class="btn btn-secondary kc-linked-source-open" (click)="open()">
      {{ 'common.linked-open' | translate: { name: name } }}
    </button>
  }`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLinkedSourceLinkComponent {
  private readonly bridge = inject(KcShellBridgeService);

  readonly page = input<'settings' | 'profile'>('settings');

  protected readonly name = computed(() => {
    if (!this.bridge.listening()) return null;
    return this.bridge.roles()?.find((role) => role.role === KcShellRoleNames.LISTEN)?.name ?? null;
  });

  protected open(): void {
    this.bridge.navigate(
      `${KC_SECTION_OPEN_PATH}?${KC_SECTION_OPEN_ROLE_PARAM}=${KcShellRoleNames.LISTEN}&${KC_SECTION_OPEN_PAGE_PARAM}=${this.page()}&${KC_SECTION_OPEN_TOP_PARAM}=0`,
    );
  }
}
