// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * KC_DIALOG_OPENER opens the library's dialogs (defaults to openKcDialog over NgbModal: no dismiss while the dialog is busy, and the
 * dialog ends with its opener); an app may provide its own, e.g. to let every dismiss through once its session has ended. It lives in
 * @cogiart/common/core/dialog, so ng-bootstrap stays out of an app's first bundle until a card that opens a dialog is loaded.
 */
import { inject, InjectionToken } from '@angular/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { KcDialogOpener } from './kc-dialog-opener.interface';
import { openKcDialog } from './open-kc-dialog.helper';

export const KC_DIALOG_OPENER = new InjectionToken<KcDialogOpener>('KC_DIALOG_OPENER', {
  providedIn: 'root',
  factory: (): KcDialogOpener => {
    const modal = inject(NgbModal);
    return { open: (component, options) => openKcDialog(modal, component, options) };
  },
});