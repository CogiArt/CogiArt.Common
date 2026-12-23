// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What an app tells the section outline: the routes of its settings and profile page (default /settings and /profile) and
 * whether the shown page holds input of the app's own that is not saved yet (default no; the library's cards report theirs themselves).
 */
import { InjectionToken } from '@angular/core';
import { KcSectionsConfig } from './kc-sections-config.interface';

export const KC_SECTIONS_CONFIG = new InjectionToken<KcSectionsConfig>('KC_SECTIONS_CONFIG', { providedIn: 'root', factory: () => ({}) });
