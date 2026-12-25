// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Injectable, signal } from '@angular/core';

/** Whether this app is the one the person sees. Always true for an app that runs alone; a frame with several apps says so. */
@Injectable({ providedIn: 'root' })
export class KcFrontService {
  private readonly value = signal(true);
  readonly front = this.value.asReadonly();

  set(front: boolean): void {
    this.value.set(front);
  }
}
