// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Remembers for which navigation the owner answered that unsaved input may be discarded, so that nothing asks a second time.
 * @param navigationId - The id of the router navigation that was running when the owner agreed
 */
import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';

@Injectable({ providedIn: 'root' })
export class KcLeaveAnswerService {
  private readonly router = inject(Router, { optional: true });
  private navigationId: number | null = null;

  remember(): void {
    this.navigationId = this.router?.currentNavigation()?.id ?? null;
  }

  given(navigationId: number | null): boolean {
    return navigationId !== null && navigationId === this.navigationId;
  }
}
