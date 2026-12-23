// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The request context for a background request.
 * @param background - False for the same call made by the person, so one method can serve both
 */
import { HttpContext } from '@angular/common/http';
import { KC_BACKGROUND_REQUEST } from './kc-background-request.token';

export function kcBackgroundContext(background = true): HttpContext {
  return new HttpContext().set(KC_BACKGROUND_REQUEST, background);
}
