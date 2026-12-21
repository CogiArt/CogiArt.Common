// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells an app page whether it is hosted inside the client shell. The marker is read once, from the window of the injected
 * document, when the service is created; the service touches no auth, data or navigation.
 * @param contract - Contract version announced by the shell, or null when the page is not hosted
 * @param isHosted - True when a valid shell marker was found
 */
import { DOCUMENT } from '@angular/common';
import { computed, inject, Injectable, signal } from '@angular/core';
import { kcShellContract } from './kc-shell-host.helper';

@Injectable({ providedIn: 'root' })
export class KcShellHostService {
  private readonly detected = signal<number | null>(kcShellContract(inject(DOCUMENT).defaultView));

  readonly contract = this.detected.asReadonly();
  readonly isHosted = computed(() => this.detected() !== null);
}
