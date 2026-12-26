// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { InjectionToken } from '@angular/core';
import { KcOwnProofWholePage } from './kc-own-proof-whole-page.interface';

/** The whole page a small window leads to when a passkey does not work there. Without it the window only says so. */
export const KC_OWN_PROOF_WHOLE_PAGE = new InjectionToken<KcOwnProofWholePage | null>('KC_OWN_PROOF_WHOLE_PAGE', {
  providedIn: 'root',
  factory: () => null,
});
