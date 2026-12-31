// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Confirms the owner again before a sensitive change (the API answered "fresh sign-in required"): the password and, when the owner has
 * an authenticator, its current code; a success renews the sign-in time of this session (output confirmed). The form keeps the typed
 * values only in its signals and clears them after every answer and when the session ends. Where the
 * owner signs in at the house, the app has no password to ask for: it shows the proof at the house in its place.
 * @param needsCode - The owner has an authenticator, so the form asks for its code
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output, signal, ElementRef, Injector } from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { KcHouseProofComponent } from '../../house-return/kc-house-proof.component';
import { authFailure } from '../shared/auth-failure.helper';
import { AuthErrorText } from '../shared/auth-error-text.interface';
import { authErrorText, inputValue } from '../shared/auth-form.helper';
import { DataAuthService } from '../shared/data-auth.service';
import { kcForgetOnSessionEnd } from '../shared/kc-forget-on-session-end.helper';
import { SessionStateService } from '../shared/session-state.service';

@Component({
  selector: 'kc-step-up-form',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcHouseProofComponent],
  templateUrl: './kc-step-up-form.component.html',
  styleUrl: './kc-step-up-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcStepUpFormComponent {
  readonly needsCode = input(false);
  readonly confirmed = output<void>();
  protected readonly password = signal('');
  protected readonly code = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<AuthErrorText | null>(null);
  protected readonly inputValue = inputValue;
  private readonly api = inject(DataAuthService);
  private readonly session = inject(SessionStateService);
  protected readonly atHouse = computed(() => this.session.state()?.signInAtHouse === true);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    kcForgetOnSessionEnd(() => this.password() !== '' || this.code() !== '', () => {
      this.password.set('');
      this.code.set('');
    });
    focusAfterRender(inject(Injector), inject<ElementRef<HTMLElement>>(ElementRef).nativeElement, 'input, a');
  }

  protected submit(): void {
    if (this.busy() || this.password() === '') return;
    this.busy.set(true);
    this.error.set(null);
    const code = this.needsCode() ? this.code().trim() : undefined;
    this.api
      .stepUp(this.password(), code)
      .pipe(
        finalize(() => {
          this.busy.set(false);
          this.password.set('');
          this.code.set('');
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => this.confirmed.emit(),
        error: (error: unknown) => this.error.set(authErrorText(authFailure(error), this.needsCode())),
      });
  }
}