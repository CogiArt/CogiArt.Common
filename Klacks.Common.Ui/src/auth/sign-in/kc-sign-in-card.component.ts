// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Sign in": the password and, when the owner has an authenticator (or the API asks for one, 400), its current code or, after a
 * switch, one of the recovery codes. A success loads the session state again and emits signedIn; a refusal shows its text (for 429 with
 * the seconds to wait). Typed values live only in the signals of the card and are cleared after every answer; the card stores nothing.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, switchMap } from 'rxjs';
import { AuthErrorKeys } from '../shared/auth-error-keys.constants';
import { authFailure } from '../shared/auth-failure.helper';
import { AuthErrorText } from '../shared/auth-error-text.interface';
import { authErrorText, inputValue } from '../shared/auth-form.helper';
import { DataAuthService } from '../shared/data-auth.service';
import { SessionStateService } from '../shared/session-state.service';
import { SignInRequest } from '../shared/sign-in-request.interface';

@Component({
  selector: 'kc-sign-in-card',
  imports: [TranslateModule],
  templateUrl: './kc-sign-in-card.component.html',
  styleUrl: './kc-sign-in-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcSignInCardComponent {
  readonly signedIn = output<void>();
  protected readonly password = signal('');
  protected readonly code = signal('');
  protected readonly useRecoveryCode = signal(false);
  protected readonly codeAsked = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<AuthErrorText | null>(null);
  protected readonly inputValue = inputValue;
  private readonly api = inject(DataAuthService);
  private readonly session = inject(SessionStateService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly needsCode = computed(() => this.codeAsked() || this.session.state()?.secondFactorRequired === true);

  protected toggleRecoveryCode(): void {
    this.useRecoveryCode.update((value) => !value);
    this.code.set('');
  }

  protected submit(): void {
    if (this.busy() || this.password() === '') return;
    this.busy.set(true);
    this.error.set(null);
    this.api
      .signIn(this.request())
      .pipe(
        switchMap(() => this.session.load()),
        finalize(() => {
          this.busy.set(false);
          this.password.set('');
          this.code.set('');
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => this.signedIn.emit(),
        error: (error: unknown) => {
          const failure = authFailure(error);
          if (failure.errorKey === AuthErrorKeys.CODE_REQUIRED) this.codeAsked.set(true);
          this.error.set(authErrorText(failure));
        },
      });
  }

  private request(): SignInRequest {
    const code = this.code().trim();
    if (!this.needsCode() || code === '') return { password: this.password() };
    return this.useRecoveryCode() ? { password: this.password(), recoveryCode: code } : { password: this.password(), code };
  }
}