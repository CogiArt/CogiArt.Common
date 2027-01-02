// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the contract version of the client shell from a window-like object, or null when the page is not hosted by a shell.
 * Valid only when the marker global is an object whose contract is an integer of at least KC_SHELL_MIN_CONTRACT; never throws.
 * kcShellSwitchesRole says whether a valid marker also announces that the shell switches the role on request, kcShellSharesAppearance
 * whether it announces that it shares theme and language between the apps, kcShellPassesSignIn whether it passes a sign-in on,
 * kcShellHasHouse whether a house is set up, kcShellFollowsMicrophone whether it takes a microphone that is on along.
 * @param view - The window (or a stand-in) to read the marker from; null or undefined means no window
 */
import { KC_SHELL_APPEARANCE_PROPERTY, KC_SHELL_CONFIRM_PROPERTY, KC_SHELL_CONTRACT_PROPERTY, KC_SHELL_FOLLOWS_MICROPHONE_PROPERTY, KC_SHELL_FRAME_PROPERTY, KC_SHELL_HOUSE_PROPERTY, KC_SHELL_MARKER, KC_SHELL_MIN_CONTRACT, KC_SHELL_ONE_BAR_PROPERTY, KC_SHELL_OPEN_ITEM_FROM_PANEL_PROPERTY, KC_SHELL_OPEN_ITEM_PROPERTY, KC_SHELL_SHOW_PAGE_PROPERTY, KC_SHELL_SIGN_IN_PROPERTY, KC_SHELL_SWITCHES_ROLE_PROPERTY } from './kc-shell.constants';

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

function announces(view: object | null | undefined, property: string): boolean {
  try {
    if (kcShellContract(view) === null) return false;
    const marker = Reflect.get(view as object, KC_SHELL_MARKER) as object;
    return Reflect.get(marker, property) === true;
  } catch {
    return false;
  }
}

export function kcShellSwitchesRole(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_SWITCHES_ROLE_PROPERTY);
}

export function kcShellSharesAppearance(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_APPEARANCE_PROPERTY);
}

export function kcShellPassesSignIn(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_SIGN_IN_PROPERTY);
}

export function kcShellHasHouse(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_HOUSE_PROPERTY);
}

export function kcShellFollowsMicrophone(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_FOLLOWS_MICROPHONE_PROPERTY);
}

export function kcShellPassesConfirm(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_CONFIRM_PROPERTY);
}

export function kcShellShowsFrame(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_FRAME_PROPERTY);
}

/** The one bar and the one chat window a frame has for all apps; never without the frame itself. */
export function kcShellShowsOneBar(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_FRAME_PROPERTY) && announces(view, KC_SHELL_ONE_BAR_PROPERTY);
}

export function kcShellOpensItems(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_OPEN_ITEM_PROPERTY);
}

export function kcShellOpensItemsFromPanel(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_OPEN_ITEM_FROM_PANEL_PROPERTY);
}

export function kcShellShowsPages(view: object | null | undefined): boolean {
  return announces(view, KC_SHELL_SHOW_PAGE_PROPERTY);
}
