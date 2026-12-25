// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { InjectionToken } from '@angular/core';

/** Runs an app's main module. */
export const KC_FRAME_IMPORT = new InjectionToken<(url: string) => Promise<unknown>>('KC_FRAME_IMPORT', {
  providedIn: 'root',
  factory: () => (url: string) => import(/* @vite-ignore */ url),
});
