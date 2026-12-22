// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Decides whether a card shows the library's step-up form after a refusal that asks for a fresh sign-in. The form is offered only
 * when the app has the sign-in of the library: its second factor route then says whether a code is needed. Provided per card.
 * @param form - What the step-up form needs; null while no form is shown
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { authFailure } from '../../auth/shared/auth-failure.helper';
import { DataAuthService } from '../../auth/shared/data-auth.service';
import { AppLinkStepUp } from './app-link-step-up.interface';

@Injectable()
export class AppLinkStepUpService {
  private readonly auth = inject(DataAuthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly state = signal<AppLinkStepUp | null>(null);
  readonly form = this.state.asReadonly();

  offer(error: unknown): void {
    if (!authFailure(error).freshSignInRequired) return;
    this.auth
      .secondFactor()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (status) => this.state.set({ needsCode: status.totpEnabled === true }),
        error: () => this.state.set(null),
      });
  }

  close(): void {
    this.state.set(null);
  }
}
