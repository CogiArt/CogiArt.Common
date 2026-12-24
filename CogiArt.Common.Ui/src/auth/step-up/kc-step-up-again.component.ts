// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The step before a sensitive change inside a card that sends the change again by itself: what happens then, the step-up form
 * (which leads to the house where the app has no password) and Cancel; after five minutes a sentence that nothing happened.
 * Whether a code is asked comes from the second factor route.
 * @param kept - The kept call of the card; confirming sends it once, Cancel drops it
 */
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { catchError, map, of } from 'rxjs';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { DataAuthService } from '../shared/data-auth.service';
import { KcKeptCall } from './kc-kept-call';
import { KcStepUpFormComponent } from './kc-step-up-form.component';

@Component({
  selector: 'kc-step-up-again',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcStepUpFormComponent],
  template: `
    @if (kept().after(); as after) {
      <p id="kc-step-up-after">{{ after.key | translate: after.params }}</p>
      @if (needsCode() !== undefined) {
        <kc-step-up-form [needsCode]="needsCode() === true" (confirmed)="kept().proven()" />
      }
      <button type="button" class="btn btn-secondary" id="kc-step-up-cancel" (click)="kept().drop()">{{ 'common.cancel' | translate }}</button>
    }
    <div role="status">
      @if (kept().lapsed()) {
        <p id="kc-step-up-lapsed">{{ 'auth.step-up.lapsed' | translate }}</p>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcStepUpAgainComponent {
  readonly kept = input.required<KcKeptCall>();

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
