// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The clock of the demo's house page: the real one, plus a way to let the time of the shown request run out at once.
 * @param run - What happens when the time is up
 * @param ms - The time
 */
import { KcHouseClock } from '@cogiart/common/house-way';

let due: (() => void) | null = null;

export const demoHouseClock: KcHouseClock = (run, ms) => {
  const timer = setTimeout(run, ms);
  due = run;
  return () => {
    clearTimeout(timer);
    due = null;
  };
};

export function expireDemoHouseRequest(): void {
  due?.();
}
