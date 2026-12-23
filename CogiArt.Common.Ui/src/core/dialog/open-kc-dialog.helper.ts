// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens a dialog with the rules every dialog of the library follows: its title gives it its accessible name; Esc, the backdrop and a
 * dismiss are refused while the dialog is busy (or while canLeave says no), but always let through once the opener has ended (browser
 * back); and the dialog is dismissed when its opener ends, so it never stays open over the next page and never writes into a page
 * that is gone. The default of KC_DIALOG_OPENER; an app wraps it to add its own rule (e.g. "signed out lets every dismiss through").
 * @param modal - The NgbModal service
 * @param component - The dialog component
 * @param options - Injector of the opener, title id and the optional rules (see KcDialogOptions)
 */
import { DestroyRef, Type } from '@angular/core';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { KcDialogOptions } from './kc-dialog-options.interface';

const STATIC_BACKDROP = 'static';

const reportsBusy = (dialog: unknown): dialog is { busy: () => boolean } =>
  typeof dialog === 'object' && dialog !== null && typeof (dialog as { busy?: unknown }).busy === 'function';

const notBusy = (dialog: unknown): boolean => !reportsBusy(dialog) || !dialog.busy();

export function openKcDialog<TDialog>(modal: NgbModal, component: Type<TDialog>, options: KcDialogOptions<TDialog>): NgbModalRef {
  const canLeave = options.canLeave ?? notBusy;
  let ownerEnded = false;
  const ref: NgbModalRef = modal.open(component, {
    injector: options.injector,
    ariaLabelledBy: options.titleId,
    size: options.size,
    backdrop: options.staticBackdrop ? STATIC_BACKDROP : true,
    keyboard: options.keyboard ?? true,
    beforeDismiss: () => ownerEnded || canLeave(ref.componentInstance as TDialog),
  });
  options.configure?.(ref.componentInstance as TDialog);
  const stopWatching = options.injector.get(DestroyRef).onDestroy(() => {
    ownerEnded = true;
    if (options.dismissWhenOwnerEnds ?? true) ref.dismiss();
  });
  ref.result.then(stopWatching, stopWatching);
  return ref;
}
