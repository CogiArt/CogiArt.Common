// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Set up": the first owner sets the password (twice, with the length rules of the API) and, when the app asks for it, the setup
 * code, taken from a setup link ("#code=..." in the page address, removed from the address and the history at once) or typed. When the
 * API needs an authenticator at setup (server mode), the card starts its set-up with the setup code, shows the QR code and the secret
 * and sends the current code with the setup; the recovery codes of the answer are shown once, and only after they are dismissed does the
 * card load the session state again and emit done (an app that switches pages by the state would hide them otherwise). A code taken from the link
 * is not typed input, only a code that was changed and is not empty counts as unsaved.
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { KcQrCodeComponent } from '../qr-code/kc-qr-code.component';
import { KcRecoveryCodesComponent } from '../recovery-codes/kc-recovery-codes.component';
import { AuthErrorKeys } from '../shared/auth-error-keys.constants';
import { authFailure } from '../shared/auth-failure.helper';
import { AuthErrorText } from '../shared/auth-error-text.interface';
import { authErrorText, inputValue } from '../shared/auth-form.helper';
import { DataAuthService } from '../shared/data-auth.service';
import { SessionStateService } from '../shared/session-state.service';
import { takeSetupLinkCode } from '../shared/setup-link-code.helper';
import { TotpEnrolment } from '../shared/totp-enrolment.interface';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';

@Component({
  selector: 'kc-setup-card',
  imports: [TranslateModule, KcQrCodeComponent, KcRecoveryCodesComponent],
  templateUrl: './kc-setup-card.component.html',
  styleUrl: './kc-setup-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcSetupCardComponent implements OnInit {
  readonly done = output<void>();
  /** True shows no field for a code that came with the setup link, until the API refuses a call. */
  readonly hideLinkSetupCode = input(false);
  private readonly refusedOnce = signal(false);
  protected readonly setupCode = signal('');
  protected readonly password = signal('');
  protected readonly repeat = signal('');
  protected readonly code = signal('');
  protected readonly enrolment = signal<TotpEnrolment | null>(null);
  protected readonly recoveryCodes = signal<readonly string[] | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<AuthErrorText | null>(null);
  protected readonly inputValue = inputValue;
  private readonly api = inject(DataAuthService);
  private readonly session = inject(SessionStateService);
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);
  private readonly linkCode = signal('');
  protected readonly state = this.session.state;
  protected readonly needsSetupCode = computed(() => this.state()?.setupCodeRequired === true);
  protected readonly needsAuthenticator = computed(() => this.state()?.secondFactorRequired === true);

  protected readonly setupCodeHidden = computed(
    () => this.hideLinkSetupCode() && !this.refusedOnce() && this.linkCode() !== '' && this.setupCode() === this.linkCode(),
  );

  constructor() {
    kcReportUnsavedInput({
      input: () => this.password() !== '' || this.repeat() !== '' || this.typedSetupCode(),
      once: () => this.enrolment() !== null,
    });
  }

  ngOnInit(): void {
    const view = this.document.defaultView;
    const linkCode = view === null ? null : takeSetupLinkCode(view.location, view.history);
    if (linkCode === null) return;
    this.linkCode.set(linkCode);
    this.setupCode.set(linkCode);
  }

  protected startAuthenticator(): void {
    if (this.busy()) return;
    this.send(this.api.startSetupAuthenticator(this.setupCodeValue()), (enrolment) => this.enrolment.set(enrolment));
  }

  protected submit(): void {
    if (this.busy()) return;
    const ruleError = this.passwordRuleError();
    if (ruleError !== null) {
      this.error.set(ruleError);
      return;
    }
    const enrolment = this.enrolment();
    if (this.needsAuthenticator() && enrolment === null) {
      this.error.set({ key: AuthErrorKeys.NO_ENROLMENT, params: {} });
      return;
    }
    const body = {
      password: this.password(),
      setupCode: this.setupCodeValue(),
      enrolmentId: enrolment?.enrolmentId ?? undefined,
      code: enrolment === null ? undefined : this.code().trim(),
    };
    this.send(this.api.setUp(body), (answer) => {
      this.password.set('');
      this.repeat.set('');
      this.setupCode.set('');
      this.enrolment.set(null);
      if (answer !== null && answer.recoveryCodes.length > 0) {
        this.recoveryCodes.set(answer.recoveryCodes);
        return;
      }
      this.finish();
    });
  }

  protected finish(): void {
    this.recoveryCodes.set(null);
    this.session
      .load()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.done.emit());
  }

  private typedSetupCode(): boolean {
    return this.setupCode() !== '' && this.setupCode() !== this.linkCode();
  }

  private setupCodeValue(): string | undefined {
    const value = this.setupCode().trim();
    return this.needsSetupCode() && value !== '' ? value : undefined;
  }

  private passwordRuleError(): AuthErrorText | null {
    const min = this.state()?.passwordMinLength ?? 0;
    const max = this.state()?.passwordMaxLength ?? Number.MAX_SAFE_INTEGER;
    const length = this.password().length;
    if (length < min || length > max) return { key: AuthErrorKeys.PASSWORD_RULES, params: { min, max } };
    if (this.password() !== this.repeat()) return { key: AuthErrorKeys.PASSWORD_MISMATCH, params: {} };
    return null;
  }

  private send<T>(call: Observable<T>, onSuccess: (answer: T) => void): void {
    this.busy.set(true);
    this.error.set(null);
    call
      .pipe(
        finalize(() => {
          this.busy.set(false);
          this.code.set('');
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: onSuccess,
        error: (error: unknown) => {
          this.refusedOnce.set(true);
          const text = authErrorText(authFailure(error));
          const min = this.state()?.passwordMinLength ?? 0;
          const max = this.state()?.passwordMaxLength ?? 0;
          this.error.set({ key: text.key, params: { ...text.params, min, max } });
        },
      });
  }
}