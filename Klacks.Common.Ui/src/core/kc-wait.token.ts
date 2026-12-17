// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one way the library waits between two polls: a function that emits once after the given milliseconds. Specs replace it
 * with a manual double, so no spec needs fake timers.
 */
import { InjectionToken } from '@angular/core';
import { map, Observable, timer } from 'rxjs';

export type KcWaitFn = (milliseconds: number) => Observable<void>;

export const KC_WAIT = new InjectionToken<KcWaitFn>('KC_WAIT', {
  providedIn: 'root',
  factory: () => (milliseconds: number) => timer(milliseconds).pipe(map(() => undefined)),
});
