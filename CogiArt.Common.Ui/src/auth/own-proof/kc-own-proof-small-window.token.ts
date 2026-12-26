// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { inject, InjectionToken } from '@angular/core';

/**
 * Whether this page is a small window that only confirms: with a passkey offered it then never asks for password and code. By
 * default a window another page opened; a confirmation page may say so itself.
 */
export const KC_OWN_PROOF_SMALL_WINDOW = new InjectionToken<boolean>('KC_OWN_PROOF_SMALL_WINDOW', {
  providedIn: 'root',
  factory: () => inject(DOCUMENT).defaultView?.opener != null,
});
