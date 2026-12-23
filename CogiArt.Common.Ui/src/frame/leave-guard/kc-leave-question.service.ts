// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Asks "Discard changes?" with the library's confirm dialog. While the question is open, another navigation waits for the same
 * answer instead of opening a second dialog.
 * @param ask - Resolves true when the owner discards, false when the dialog is cancelled or dismissed; once: a value that cannot be
 * shown again is on the page, and the question says so
 */
import { inject, Injectable, Injector } from '@angular/core';
import { KcLeaveAnswerService } from './kc-leave-answer.service';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';

const DISCARD_DIALOG = {
  titleKey: 'frame.discard-title',
  messageKey: 'frame.discard-message',
  confirmKey: 'frame.discard-confirm',
};
const DISCARD_ONCE_MESSAGE_KEY = 'frame.discard-once-message';

@Injectable({ providedIn: 'root' })
export class KcLeaveQuestionService {
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly answer = inject(KcLeaveAnswerService);
  private open: Promise<boolean> | null = null;

  ask(once = false): Promise<boolean> {
    this.open ??= this.dialogs
      .open(KcConfirmDialogComponent, {
        injector: this.injector,
        titleId: KC_CONFIRM_DIALOG_TITLE_ID,
        configure: (confirm) => confirm.configure(once ? { ...DISCARD_DIALOG, messageKey: DISCARD_ONCE_MESSAGE_KEY } : DISCARD_DIALOG),
      })
      .result.then(
        () => {
          this.answer.remember();
          return true;
        },
        () => false,
      )
      .finally(() => (this.open = null));
    return this.open;
  }
}
