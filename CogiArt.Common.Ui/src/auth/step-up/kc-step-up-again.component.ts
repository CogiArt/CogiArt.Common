// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The step before a sensitive change inside a card that sends the change again afterwards: the step-up form (which leads to the
 * house where the app has no password) and Cancel. The card shows it while it keeps the call to repeat; on confirmed it sends
 * that call once, on cancelled it drops it. Whether a code is asked comes from the second factor route. A call that holds a secret
 * is not kept for ever: with keepsSecret, lapsed tells the card after five minutes to drop it.
 * @param keepsSecret - The kept call holds a secret
 * @param confirmed - The owner is proven; send the kept call
 * @param cancelled - The owner gave up; drop the kept call
 * @param lapsed - Five minutes passed over a call with a secret; drop it and say that one has to start again
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, NgZone, OnInit, output } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { catchError, map, of } from 'rxjs';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { DataAuthService } from '../shared/data-auth.service';
import { KcStepUpFormComponent } from './kc-step-up-form.component';
import { KC_STEP_UP_SECRET_KEPT_MS } from './kc-step-up.constants';

@Component({
  selector: 'kc-step-up-again',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcStepUpFormComponent],
  template: `
    @if (needsCode() !== undefined) {
      <kc-step-up-form [needsCode]="needsCode() === true" (confirmed)="confirmed.emit()" />
    }
    <button type="button" class="btn btn-secondary" id="kc-step-up-cancel" (click)="cancelled.emit()">{{ 'common.cancel' | translate }}</button>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcStepUpAgainComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  private readonly zone = inject(NgZone);

  readonly keepsSecret = input(false);
  readonly lapsed = output<void>();
  readonly confirmed = output<void>();
  readonly cancelled = output<void>();

  protected readonly needsCode = toSignal(
    inject(DataAuthService)
      .secondFactor()
      .pipe(
        map((status) => status.totpEnabled === true),
        // Without the answer the form could miss the code field: none is shown.
        catchError(() => of(undefined)),
      ),
  );

  ngOnInit(): void {
    if (!this.keepsSecret()) return;
    // Outside the zone: five waiting minutes must not keep the app from being stable.
    const timer = this.zone.runOutsideAngular(() => setTimeout(() => this.zone.run(() => this.lapsed.emit()), KC_STEP_UP_SECRET_KEPT_MS));
    this.destroyRef.onDestroy(() => clearTimeout(timer));
  }
}
