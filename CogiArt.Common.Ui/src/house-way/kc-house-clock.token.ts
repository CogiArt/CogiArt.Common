// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The clock a request expires by; a spec or the stand-in puts its own in its place. */
import { InjectionToken } from '@angular/core';
import { KcHouseClock } from './kc-house-clock.type';

export const KC_HOUSE_CLOCK = new InjectionToken<KcHouseClock>('KC_HOUSE_CLOCK', {
  providedIn: 'root',
  factory: () => (run, ms) => {
    const timer = setTimeout(run, ms);
    return () => clearTimeout(timer);
  },
});
