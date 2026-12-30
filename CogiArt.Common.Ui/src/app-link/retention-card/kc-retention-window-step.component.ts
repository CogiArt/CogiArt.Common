// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A shorter time for keeping conversations, in the protected window: it is sent with the window step held, so the proof dialog is
 * the one window that says what gets deleted and from when and asks for password and code; opening the window alone changes nothing.
 * A time that is not shorter than the one in force is not sent: the window only says that there is nothing to do. Where a change takes
 * no proof of its own, this window sends nothing at all.
 * @param reference - The chosen number of days
 * @param stepEnded - True when the shorter time now waits, false when it was given up
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { KcWindowStep } from '../../auth/own-proof/kc-window-step.service';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { appLinkErrorKey } from '../shared/app-link-error-key.helper';
import { DataConversationRetentionService } from '../shared/data-conversation-retention.service';
import { KC_RETENTION_ROUTE, KC_RETENTION_SHORTEN_ACTION } from '../shared/retention-window-step.constants';

const UNKNOWN_KEY = 'errors.generic';
const DAYS = /^\d{1,4}$/;

@Component({
  selector: 'kc-retention-window-step',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule],
  template: `
    <div role="alert">
      @if (errorKey(); as key) {
        <p class="alert alert-danger">{{ key | translate }}</p>
        <button type="button" class="btn btn-secondary" (click)="stepEnded.emit(false)">{{ 'common.close' | translate }}</button>
      } @else if (nothingToDo()) {
        <p class="alert alert-info">{{ 'app-link.retention.nothing-to-shorten' | translate }}</p>
        <button type="button" class="btn btn-secondary" (click)="stepEnded.emit(false)">{{ 'common.close' | translate }}</button>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcRetentionWindowStepComponent implements OnInit {
  readonly reference = input.required<string>();
  readonly stepEnded = output<boolean>();

  protected readonly errorKey = signal<string | null>(null);
  protected readonly nothingToDo = signal(false);
  private readonly api = inject(DataConversationRetentionService);
  private readonly windowStep = inject(KcWindowStep);
  private readonly destroyRef = inject(DestroyRef);

  ngOnInit(): void {
    this.destroyRef.onDestroy(() => this.windowStep.release());
    const reference = this.reference();
    if (!DAYS.test(reference)) {
      this.errorKey.set(UNKNOWN_KEY);
      return;
    }
    this.api
      .read()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (current) => {
          if (!current.proofPerChange) this.errorKey.set(UNKNOWN_KEY);
          else if (current.days !== null && Number(reference) >= current.days) this.nothingToDo.set(true);
          else this.shorten(reference);
        },
        error: (error: unknown) => this.errorKey.set(appLinkErrorKey(error)),
      });
  }

  private shorten(reference: string): void {
    this.windowStep.hold({ ...KC_RETENTION_SHORTEN_ACTION, target: reference }, 'PUT', KC_RETENTION_ROUTE);
    this.api
      .set(Number(reference))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.end(true),
        error: (error: unknown) => {
          const key = appLinkErrorKey(error);
          this.windowStep.release();
          // A given-up proof is a cancel, not an error to read.
          if (key === AuthErrorKeys.PROOF_NEEDED) this.stepEnded.emit(false);
          else this.errorKey.set(key);
        },
      });
  }

  private end(made: boolean): void {
    this.windowStep.release();
    this.stepEnded.emit(made);
  }
}
