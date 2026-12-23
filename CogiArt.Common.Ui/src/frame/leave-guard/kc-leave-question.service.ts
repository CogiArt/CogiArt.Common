// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Asks "Discard changes?" with the library's confirm dialog. While the question is open, another navigation waits for the same
 * answer instead of opening a second dialog.
 * @param ask - Resolves true when the owner discards, false when the dialog is cancelled or dismissed
 */
import { inject, Injectable, Injector } from '@angular/core';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';

const DISCARD_DIALOG = {
  titleKey: 'frame.discard-title',
  messageKey: 'frame.discard-message',
  confirmKey: 'frame.discard-confirm',
};

@Injectable({ providedIn: 'root' })
export class KcLeaveQuestionService {
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private open: Promise<boolean> | null = null;

  ask(): Promise<boolean> {
    this.open ??= this.dialogs
      .open(KcConfirmDialogComponent, {
        injector: this.injector,
        titleId: KC_CONFIRM_DIALOG_TITLE_ID,
        configure: (confirm) => confirm.configure(DISCARD_DIALOG),
      })
      .result.then(
        () => true,
        () => false,
      )
      .finally(() => (this.open = null));
    return this.open;
  }
}
