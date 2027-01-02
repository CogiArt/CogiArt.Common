// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Giving a linked app the owner's details only for replacing, or taking that back, in the protected window: it reads the connection
 * from the server and sends the change at once, which asks for the own proof in both directions. The proof dialog names the app and,
 * when giving, every detail that goes out; exactly these are allowed. Opening the window alone changes nothing.
 * @param reference - What to do and the id of the connection: «on-» or «off-» in front of the id
 * @param stepEnded - Emits true once changed, false once given up
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, switchMap, throwError } from 'rxjs';
import { KC_OWN_PROOF_ACTIONS } from '../../auth/own-proof/kc-own-proof-actions.constants';
import { KcWindowStep } from '../../auth/own-proof/kc-window-step.service';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { HttpStatus, statusOf } from '../../core';
import { KC_LLM_SWITCH_OFF, KC_LLM_SWITCH_ON } from '../../llm/shared/llm-window-step.constants';
import { appLinkErrorKey } from '../shared/app-link-error-key.helper';
import { APP_LINK_CLIENT_GONE_KEY } from '../shared/app-link-error-keys.constants';
import { appLinkMaskingRoute } from '../shared/app-link-routes.constants';
import { DataAppLinkService } from '../shared/data-app-link.service';

@Component({
  selector: 'kc-app-mask-window-step',
  imports: [TranslateModule],
  template: `
    <div role="alert">
      @if (errorKey(); as key) {
        <p class="alert alert-danger">{{ key | translate }}</p>
        <button type="button" class="btn btn-secondary" (click)="stepEnded.emit(false)">{{ 'common.close' | translate }}</button>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcAppMaskWindowStepComponent implements OnInit {
  readonly reference = input.required<string>();
  readonly stepEnded = output<boolean>();

  private readonly api = inject(DataAppLinkService);
  private readonly windowStep = inject(KcWindowStep);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly errorKey = signal<string | null>(null);

  ngOnInit(): void {
    this.destroyRef.onDestroy(() => this.windowStep.release());
    const reference = this.reference();
    const allow = reference.startsWith(KC_LLM_SWITCH_ON);
    const prefix = allow ? KC_LLM_SWITCH_ON : KC_LLM_SWITCH_OFF;
    const id = reference.startsWith(prefix) ? reference.slice(prefix.length) : null;
    this.api
      .clients()
      .pipe(
        switchMap((list) => {
          const client = list.clients.find((entry) => entry.id === id && entry.state !== 'Revoked' && entry.maskKinds);
          if (client === undefined) return throwError(() => APP_LINK_CLIENT_GONE_KEY);
          if (!allow) this.windowStep.hold({ ...KC_OWN_PROOF_ACTIONS.appMaskStop, target: client.label }, 'DELETE', appLinkMaskingRoute(client.id));
          return this.api.setMasking(client.id, allow, client.maskKinds ?? [], client.label);
        }),
        finalize(() => this.windowStep.release()),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => this.stepEnded.emit(true),
        error: (error: unknown) => this.failed(error),
      });
  }

  // A given-up proof is a cancel, not an error to read.
  private failed(error: unknown): void {
    if (error === APP_LINK_CLIENT_GONE_KEY || statusOf(error) === HttpStatus.NOT_FOUND) return this.errorKey.set(APP_LINK_CLIENT_GONE_KEY);
    const key = appLinkErrorKey(error);
    if (key === AuthErrorKeys.PROOF_NEEDED) this.stepEnded.emit(false);
    else this.errorKey.set(key);
  }
}
