// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { KcShellBridgeService } from '../../core/shell/kc-shell-bridge.service';
import { kcShellShowsFrame } from '../../core/shell/kc-shell-host.helper';
import { KcShellMessageType } from '../../core/shell/kc-shell-message.constants';
import { KC_SHELL_FRONT_PATH, KC_SHELL_FRONT_ROLE_PARAM } from '../../core/shell/kc-shell.constants';
import { KcBarRoleName } from '../../bar/kc-bar-role.type';

/**
 * The one place that knows which app is in front. In a browser the person's choice counts at once. In a client that shows the
 * apps in one frame, the choice is only asked for, and the client's answer counts.
 */
@Injectable({ providedIn: 'root' })
export class KcFrameFrontService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly inClient = kcShellShowsFrame(inject(DOCUMENT).defaultView);
  private readonly value = signal<KcBarRoleName | null>(null);
  readonly role = this.value.asReadonly();

  constructor() {
    if (!this.inClient) return;
    const forget = this.bridge.onMessage((message) => {
      if (message.type === KcShellMessageType.FRONT) this.value.set(message.role);
    });
    inject(DestroyRef).onDestroy(forget);
    this.bridge.start();
  }

  /** The app the address names when the page loads; a client corrects it by its own message. */
  start(role: KcBarRoleName): void {
    this.value.set(role);
  }

  choose(role: KcBarRoleName): void {
    if (this.inClient) this.bridge.signal(`${KC_SHELL_FRONT_PATH}?${KC_SHELL_FRONT_ROLE_PARAM}=${role}`);
    else this.value.set(role);
  }
}
