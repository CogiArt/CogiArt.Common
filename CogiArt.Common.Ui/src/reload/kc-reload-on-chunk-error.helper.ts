// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The navigation error handler of the CogiArt apps: provideRouter(routes, withNavigationErrorHandler(kcReloadOnChunkError)).
 * A part of the app that cannot be loaded (mostly after an update) loads the target page in full (KcReloadAfterUpdateService);
 * every other navigation error stays as it is. The navigation itself still fails.
 * @param error - The router's navigation error
 */
import { inject } from '@angular/core';
import { NavigationError } from '@angular/router';
import { kcIsChunkLoadError } from './kc-is-chunk-load-error.helper';
import { KcReloadAfterUpdateService } from './kc-reload-after-update.service';

export function kcReloadOnChunkError(error: NavigationError): void {
  if (kcIsChunkLoadError(error.error)) inject(KcReloadAfterUpdateService).open(error.url, error.id);
}
