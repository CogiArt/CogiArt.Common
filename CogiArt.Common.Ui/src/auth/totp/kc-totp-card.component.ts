// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Authenticator app": shows whether the sign-in asks for a code of an authenticator app, since when and how many recovery codes
 * are left. Off: a set-up shows the QR code and the secret (once, for typing it in by hand) and is confirmed with the current code; the
 * answer's recovery codes are shown once. On: new recovery codes (with a current code, unless this session signed in with a recovery
 * code) and, where the API allows it (not in the server mode), the removal with a code. When the API asks for a fresh sign-in first,
 * the card shows the step-up form and the owner repeats the action. Secrets, codes and recovery codes live only in the signals of the
 * card, never in a storage or a log. After a set-up is confirmed the session state is read again only once the codes are dismissed,
 * so an app that switches its view by that state cannot take them away.
 * When the session ends, an unconfirmed secret and a typed code go at once; new recovery codes stay, they are valid already.
 * No notice pops up at the confirmation: it could cover codes that are shown only once; a quiet line below them says that the API ended
 * every other session. A 409 closes a started set-up, which the API has dropped by then.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal, ElementRef, Injector } from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { KC_NOTIFIER, KcIconCommandDirective, KcTimestampPipe, LoadedResource } from '../../core';
import { LanguageService } from '../../language';
import { KcQrCodeComponent } from '../qr-code/kc-qr-code.component';
import { KcRecoveryCodesComponent } from '../recovery-codes/kc-recovery-codes.component';
import { KcStepUpFormComponent } from '../step-up/kc-step-up-form.component';
import { AuthErrorKeys } from '../shared/auth-error-keys.constants';
import { AUTH_ICONS } from '../shared/auth-icons.constants';
import { authFailure } from '../shared/auth-failure.helper';
import { AuthErrorText } from '../shared/auth-error-text.interface';
import { authErrorText, inputValue } from '../shared/auth-form.helper';
import { DataAuthService } from '../shared/data-auth.service';
import { kcForgetOnSessionEnd } from '../shared/kc-forget-on-session-end.helper';
import { SecondFactorStatus } from '../shared/second-factor-status.interface';
import { SessionStateService } from '../shared/session-state.service';
import { TotpEnrolment } from '../shared/totp-enrolment.interface';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';

const DISABLED_KEY = 'auth.totp.disabled-done';

@Component({
  selector: 'kc-totp-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcTimestampPipe, KcQrCodeComponent, KcRecoveryCodesComponent, KcStepUpFormComponent],
  templateUrl: './kc-totp-card.component.html',
  styleUrl: './kc-totp-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcTotpCardComponent implements OnInit {
  private readonly focusInjector = inject(Injector);
  private readonly focusRoot = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly api = inject(DataAuthService);
  private readonly session = inject(SessionStateService);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);
  private readonly statusResource = new LoadedResource<SecondFactorStatus | null>(() => this.api.secondFactor(), null, this.destroyRef);
  protected readonly status = this.statusResource.value;
  protected readonly loadErrorKey = this.statusResource.errorKey;
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = AUTH_ICONS;
  protected readonly enrolment = signal<TotpEnrolment | null>(null);
  protected readonly recoveryCodes = signal<readonly string[] | null>(null);
  /** True while the recovery codes are on screen, so a page around the card can drop what no longer applies. */
  readonly showsRecoveryCodes = computed(() => this.recoveryCodes() !== null);
  protected readonly code = signal('');
  protected readonly busy = signal(false);
  private readonly renewing = signal(false);
  protected readonly stepUp = signal(false);
  protected readonly error = signal<AuthErrorText | null>(null);
  protected readonly inputValue = inputValue;

  private stepUpTrigger = '';
  protected readonly othersEnded = signal(false);

  constructor() {
    kcReportUnsavedInput({ input: () => this.code() !== '', once: () => this.enrolment() !== null || this.renewing() });
    kcForgetOnSessionEnd(() => this.enrolment() !== null || this.code() !== '', () => {
      this.enrolment.set(null);
      this.code.set('');
    });
  }

  ngOnInit(): void {
    this.statusResource.load();
  }

  protected reload(): void {
    this.statusResource.load();
  }

  protected start(): void {
    this.send(this.api.startTotp(undefined), (enrolment) => {
      this.enrolment.set(enrolment);
      this.focus('#kc-totp-confirm-code');
    }, '#kc-totp-start');
  }

  protected cancel(): void {
    this.enrolment.set(null);
    this.code.set('');
    this.error.set(null);
    this.focus('#kc-totp-start');
  }

  protected confirm(): void {
    this.send(this.api.confirmTotp(this.code().trim()), (answer) => {
      this.enrolment.set(null);
      this.recoveryCodes.set(answer.recoveryCodes);
      this.othersEnded.set(true);
      this.statusResource.load();
    }, '#kc-totp-confirm');
  }

  protected renew(): void {
    const currentCode = this.status()?.replaceNeedsCurrentCode === true ? this.code().trim() : undefined;
    if (this.busy()) return;
    this.renewing.set(true);
    this.send(this.api.renewRecoveryCodes(currentCode), (answer) => {
      this.recoveryCodes.set(answer.recoveryCodes);
      this.statusResource.load();
    }, '#kc-totp-renew');
  }

  protected disable(): void {
    const code = this.status()?.ownProof === true ? undefined : this.code().trim();
    this.send(this.api.disableTotp(code), () => {
      this.notifier.success?.(DISABLED_KEY);
      this.changed();
    }, '#kc-totp-disable');
  }

  protected dismissCodes(): void {
    this.recoveryCodes.set(null);
    this.focus('#kc-totp-renew, #kc-totp-start');
    if (this.othersEnded()) this.reloadSession();
  }

  protected steppedUp(): void {
    this.stepUp.set(false);
    this.error.set({ key: 'auth.step-up.done', params: {} });
    this.focus(this.stepUpTrigger);
  }

  private changed(): void {
    this.statusResource.load();
    this.reloadSession();
  }

  private reloadSession(): void {
    this.othersEnded.set(false);
    this.session.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
  }

  private send<T>(call: Observable<T>, onSuccess: (answer: T) => void, trigger: string): void {
    if (this.busy()) return;
    this.stepUpTrigger = trigger;
    this.busy.set(true);
    this.error.set(null);
    call
      .pipe(
        finalize(() => {
          this.busy.set(false);
          this.renewing.set(false);
          this.code.set('');
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: onSuccess,
        error: (error: unknown) => {
          const failure = authFailure(error);
          this.stepUp.set(failure.freshSignInRequired);
          this.error.set(authErrorText(failure));
          if (failure.errorKey === AuthErrorKeys.NOT_POSSIBLE && this.enrolment() !== null) {
            this.enrolment.set(null);
            this.focus('#kc-totp-start');
          }
        },
      });
  }

  private focus(selector: string): void {
    focusAfterRender(this.focusInjector, this.focusRoot, selector);
  }
}
