// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The step before a sensitive change inside a card that sends the change again afterwards: the step-up form (which leads to the
 * house where the app has no password) and Cancel. The card shows it while it keeps the call to repeat; on confirmed it sends
 * that call once, on cancelled it drops it. Whether a code is asked comes from the second factor route.
 * @param confirmed - The owner is proven; send the kept call
 * @param cancelled - The owner gave up; drop the kept call
 */
import { ChangeDetectionStrategy, Component, inject, output } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { catchError, map, of } from 'rxjs';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { DataAuthService } from '../shared/data-auth.service';
import { KcStepUpFormComponent } from './kc-step-up-form.component';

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
export class KcStepUpAgainComponent {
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
}
