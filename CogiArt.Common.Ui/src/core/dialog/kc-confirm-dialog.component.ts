// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Modal body that asks the owner to confirm a destructive action. Open it with KC_DIALOG_OPENER (title id
 * KC_CONFIRM_DIALOG_TITLE_ID) and call configure(); the dialog closes with true on confirm and is dismissed on cancel.
 * @param titleKey - Translation key of the title
 * @param messageKey - Translation key of the question
 * @param messageParams - The values of the question's placeholders
 * @param confirmKey - Translation key of the confirm button
 */
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { KcRefuseHeldKeyDirective } from '../refuse-held-key/kc-refuse-held-key.directive';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { KcConfirmDialogOptions } from './kc-confirm-dialog-options.interface';

@Component({
  selector: 'kc-confirm-dialog',
  hostDirectives: [KcRefuseHeldKeyDirective],
  templateUrl: './kc-confirm-dialog.component.html',
  styleUrl: './kc-confirm-dialog.component.scss',
  imports: [TranslateModule, FontAwesomeModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcConfirmDialogComponent {
  readonly activeModal = inject(NgbActiveModal);
  readonly titleKey = signal('common.delete');
  readonly messageKey = signal('');
  readonly messageParams = signal<Readonly<Record<string, unknown>>>({});
  readonly confirmKey = signal('common.delete');
  readonly faTriangleExclamation = faTriangleExclamation;

  configure(options: KcConfirmDialogOptions): void {
    this.titleKey.set(options.titleKey);
    this.messageKey.set(options.messageKey);
    this.messageParams.set(options.messageParams ?? {});
    this.confirmKey.set(options.confirmKey);
  }
}
