// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { InjectionToken } from '@angular/core';

/**
 * True for an app shown inside a page that several apps share: theme and language belong to that page, are chosen once in the shared
 * settings, and the app follows them. False for an app that runs alone and for the shared settings themselves.
 */
export const KC_FOLLOWS_PAGE = new InjectionToken<boolean>('KC_FOLLOWS_PAGE', { providedIn: 'root', factory: () => false });
