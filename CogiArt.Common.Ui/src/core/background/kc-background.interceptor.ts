// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Adds the background header to the requests marked with KC_BACKGROUND_REQUEST. An app registers it with withInterceptors.
 */
import { HttpInterceptorFn } from '@angular/common/http';
import { KC_BACKGROUND_REQUEST } from './kc-background-request.token';
import { KC_BACKGROUND_HEADER, KC_BACKGROUND_HEADER_VALUE } from './kc-background.constants';

export const kcBackgroundInterceptor: HttpInterceptorFn = (request, next) =>
  next(request.context.get(KC_BACKGROUND_REQUEST) ? request.clone({ setHeaders: { [KC_BACKGROUND_HEADER]: KC_BACKGROUND_HEADER_VALUE } }) : request);
