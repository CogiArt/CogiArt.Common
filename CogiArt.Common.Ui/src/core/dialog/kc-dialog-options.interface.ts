// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How the dialog opener (KC_DIALOG_OPENER) opens one dialog.
 * @param injector - The injector of the opener: the dialog shares its page services, and the end of the opener ends the dialog
 * @param titleId - Id of the title element inside the dialog; it gives the dialog its accessible name
 * @param size - Optional size of the dialog
 * @param staticBackdrop - True: a click on the backdrop does not close the dialog
 * @param keyboard - False: Esc does nothing by itself; the dialog handles it (e.g. to keep typed input). Default true
 * @param configure - Hands the inputs to the new dialog
 * @param canLeave - Asked for Esc, the backdrop and every dismiss while the opener lives; default: the dialog is not busy (a
 * dialog without a busy signal may always leave)
 * @param dismissWhenOwnerEnds - True (default): the dialog is dismissed when the opener ends; false: the dialog reacts to the end
 * of its page itself, and only its dismiss is let through from then on
 */
import { Injector } from '@angular/core';

export interface KcDialogOptions<TDialog> {
  readonly injector: Injector;
  readonly titleId: string;
  readonly size?: 'lg';
  readonly staticBackdrop?: boolean;
  readonly keyboard?: boolean;
  readonly configure?: (dialog: TDialog) => void;
  readonly canLeave?: (dialog: TDialog) => boolean;
  readonly dismissWhenOwnerEnds?: boolean;
}
