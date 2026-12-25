// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What an app holds that survives a change of its own pages, so the leave guard does not ask about it, but is lost when the switcher
 * opens another app (a draft in a page that stays mounted). While the function answers true, the switcher asks first. Default no.
 */
import { InjectionToken } from '@angular/core';

export const KC_HELD_ON_APP_SWITCH = new InjectionToken<() => boolean>('KC_HELD_ON_APP_SWITCH', { providedIn: 'root', factory: () => () => false });
