// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens the library's dialogs (KC_DIALOG_OPENER). The default is openKcDialog; an app may wrap it, e.g. to let every dismiss
 * through once its session has ended.
 * @param component - The dialog component
 * @param options - Injector of the opener, title id and the optional rules
 */
import { Type } from '@angular/core';
import { NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { KcDialogOptions } from './kc-dialog-options.interface';

export interface KcDialogOpener {
  open<TDialog>(component: Type<TDialog>, options: KcDialogOptions<TDialog>): NgbModalRef;
}
