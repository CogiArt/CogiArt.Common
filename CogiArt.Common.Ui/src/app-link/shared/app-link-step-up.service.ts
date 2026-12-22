// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Decides whether a card shows the library's step-up form after a refusal that asks for a fresh sign-in. The form is offered only
 * when the app has the sign-in of the library: its second factor route then says whether a code is needed. Provided per card.
 * offer calls unavailable when no form will come (the failure asks for no fresh sign-in, or the route does not answer), so the card
 * can drop what it kept for the repeat. close also drops a lookup that is still running; unavailable is then not called.
 * @param form - What the step-up form needs; null while no form is shown
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subscription } from 'rxjs';
import { authFailure } from '../../auth/shared/auth-failure.helper';
import { DataAuthService } from '../../auth/shared/data-auth.service';
import { AppLinkStepUp } from './app-link-step-up.interface';

@Injectable()
export class AppLinkStepUpService {
  private readonly auth = inject(DataAuthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly state = signal<AppLinkStepUp | null>(null);
  readonly form = this.state.asReadonly();

  private lookup: Subscription | null = null;

  offer(error: unknown, unavailable: () => void = () => undefined): void {
    this.lookup?.unsubscribe();
    if (!authFailure(error).freshSignInRequired) {
      unavailable();
      return;
    }
    this.lookup = this.auth
      .secondFactor()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (status) => this.state.set({ needsCode: status.totpEnabled === true }),
        error: () => {
          this.state.set(null);
          unavailable();
        },
      });
  }

  close(): void {
    this.lookup?.unsubscribe();
    this.state.set(null);
  }
}
