// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the contract version of the client shell from a window-like object, or null when the page is not hosted by a shell.
 * Valid only when the marker global is an object whose contract is an integer of at least KC_SHELL_MIN_CONTRACT; never throws.
 * @param view - The window (or a stand-in) to read the marker from; null or undefined means no window
 */
import { KC_SHELL_CONTRACT_PROPERTY, KC_SHELL_MARKER, KC_SHELL_MIN_CONTRACT } from './kc-shell.constants';

export function kcShellContract(view: object | null | undefined): number | null {
  try {
    if (view === null || view === undefined) return null;
    const marker: unknown = Reflect.get(view, KC_SHELL_MARKER);
    if (typeof marker !== 'object' || marker === null) return null;
    const contract: unknown = Reflect.get(marker, KC_SHELL_CONTRACT_PROPERTY);
    return typeof contract === 'number' && Number.isInteger(contract) && contract >= KC_SHELL_MIN_CONTRACT ? contract : null;
  } catch {
    return null;
  }
}
