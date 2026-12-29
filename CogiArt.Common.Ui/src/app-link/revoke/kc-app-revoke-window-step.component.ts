// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Disconnecting a linked app, in the protected window: it reads the connection from the server and takes it back at once, which asks
 * for the own proof, whose dialog names the app. Only a connected app is taken: nothing here happens without that proof.
 * @param reference - The id of the connection
 * @param stepEnded - Emits true once disconnected, false once given up
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { switchMap, throwError } from 'rxjs';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { HttpStatus, statusOf } from '../../core';
import { appLinkErrorKey } from '../shared/app-link-error-key.helper';
import { APP_LINK_CLIENT_GONE_KEY } from '../shared/app-link-error-keys.constants';
import { DataAppLinkService } from '../shared/data-app-link.service';

@Component({
  selector: 'kc-app-revoke-window-step',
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
export class KcAppRevokeWindowStepComponent implements OnInit {
  readonly reference = input.required<string>();
  readonly stepEnded = output<boolean>();

  private readonly api = inject(DataAppLinkService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly errorKey = signal<string | null>(null);

  ngOnInit(): void {
    this.api
      .clients()
      .pipe(
        switchMap((list) => {
          const client = list.clients.find((entry) => entry.id === this.reference() && entry.state === 'Active');
          return client === undefined ? throwError(() => APP_LINK_CLIENT_GONE_KEY) : this.api.revoke(client.id, client.label);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => this.stepEnded.emit(true),
        error: (error: unknown) => this.failed(error),
      });
  }

  // A given-up proof is a cancel, not an error to read.
  private failed(error: unknown): void {
    if (error === APP_LINK_CLIENT_GONE_KEY) return this.errorKey.set(APP_LINK_CLIENT_GONE_KEY);
    if (statusOf(error) === HttpStatus.NOT_FOUND) return this.errorKey.set(APP_LINK_CLIENT_GONE_KEY);
    const key = appLinkErrorKey(error);
    if (key === AuthErrorKeys.PROOF_NEEDED) this.stepEnded.emit(false);
    else this.errorKey.set(key);
  }
}
