// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether a provider dialog shows the library's step-up form after a save that asked for a fresh sign-in. Provided per dialog.
 * @param form - What the step-up form needs: whether a code is asked, and whether the session came from the source of the shared
 *   sign-in (then the dialog explains that the app's own password is needed); null while no form is shown
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DataAuthService } from '../../../auth/shared/data-auth.service';
import { isLinkedSession } from '../../../auth/shared/session-signed-in-via.helper';
import { SessionStateService } from '../../../auth/shared/session-state.service';
import { ProviderStepUp } from './provider-step-up.interface';

@Injectable()
export class ProviderStepUpService {
  private readonly auth = inject(DataAuthService);
  private readonly session = inject(SessionStateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly current = signal<ProviderStepUp | null>(null);
  readonly form = this.current.asReadonly();

  offer(): void {
    this.auth
      .secondFactor()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (status) => this.current.set({ needsCode: status.totpEnabled === true, linked: isLinkedSession(this.session.state()) && this.session.state()?.signInAtHouse !== true }),
        error: () => this.current.set(null),
      });
  }

  close(): void {
    this.current.set(null);
  }
}
