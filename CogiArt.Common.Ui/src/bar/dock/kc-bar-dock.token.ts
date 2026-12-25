// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { InjectionToken } from '@angular/core';
import { KcBarDockRegistry } from './kc-bar-dock-registry.interface';

export const KC_BAR_DOCK = new InjectionToken<KcBarDockRegistry>('KC_BAR_DOCK');
