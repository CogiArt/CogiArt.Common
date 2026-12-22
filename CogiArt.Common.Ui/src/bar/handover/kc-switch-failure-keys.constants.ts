// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text of each reason a switch of the role did not happen. Every text names the other app; a reason without its own text
 * uses the general one, and without a name the nameless text is used.
 */
import { KcHandOverReasons } from './kc-hand-over-reason.constants';

export const KC_SWITCH_NAMELESS_KEY = 'bar.switch-not-switched';
export const KC_SWITCH_FAILED_KEY = 'bar.switch-failed';

export const KC_SWITCH_FAILURE_KEYS: Readonly<Record<string, string>> = {
  [KcHandOverReasons.NOT_FRONT]: 'bar.switch-not-front',
  [KcHandOverReasons.UNAVAILABLE]: 'bar.switch-unavailable',
  [KcHandOverReasons.BUSY]: 'bar.switch-busy',
};
