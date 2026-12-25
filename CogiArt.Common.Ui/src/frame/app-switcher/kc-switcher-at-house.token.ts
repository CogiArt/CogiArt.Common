// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says that the frame belongs to the house itself. The switcher then lists the apps connected to the house, with the house as the marked
 * entry on its settings, and asks the owner route of the house for them. Default no: the page belongs to an app.
 */
import { InjectionToken } from '@angular/core';

export const KC_SWITCHER_AT_HOUSE = new InjectionToken<boolean>('KC_SWITCHER_AT_HOUSE', { providedIn: 'root', factory: () => false });
