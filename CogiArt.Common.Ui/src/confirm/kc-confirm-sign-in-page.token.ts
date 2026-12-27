// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { InjectionToken } from '@angular/core';

/** The app's sign-in page, a path of the app that takes returnUrl. The confirmation page goes there when signed out; null leaves it at the text. */
export const KC_CONFIRM_SIGN_IN_PAGE = new InjectionToken<string | null>('KC_CONFIRM_SIGN_IN_PAGE', {
  providedIn: 'root',
  factory: () => null,
});
