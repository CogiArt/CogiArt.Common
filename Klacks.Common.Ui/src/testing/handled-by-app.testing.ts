// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A stand-in for an app that handles one kind of failure itself (KC_ERROR_HANDLED_BY_APP): a 403 whose body carries the title
 * "appRecovery". Specs answer a request with APP_HANDLED_BODY and APP_HANDLED_STATUS and expect the library to stay silent.
 */
import { HttpErrorResponse } from '@angular/common/http';

export const APP_HANDLED_TITLE = 'appRecovery';
export const APP_HANDLED_BODY = { status: 403, title: APP_HANDLED_TITLE };
export const APP_HANDLED_STATUS = { status: 403, statusText: 'Forbidden' };

export const handledByTestApp = (error: unknown): boolean =>
  error instanceof HttpErrorResponse &&
  typeof error.error === 'object' && error.error !== null && (error.error as { title?: unknown }).title === APP_HANDLED_TITLE;
