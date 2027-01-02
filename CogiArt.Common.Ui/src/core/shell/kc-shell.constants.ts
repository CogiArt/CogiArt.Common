// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Contract of the client-detection marker: the host (the client shell) injects the global KC_SHELL_MARKER, a frozen object
 * carrying the integer contract version, before the page scripts run. This is the only file that spells the marker name.
 * @param KC_SHELL_MARKER - Name of the global property on the page's window
 * @param KC_SHELL_CONTRACT_PROPERTY - Name of the property of the marker object that carries the contract version
 * @param KC_SHELL_MIN_CONTRACT - Lowest contract version a page accepts as a valid marker
 * @param KC_SHELL_SWITCHES_ROLE_PROPERTY - Name of the property that is true when the shell can switch the role on request
 * @param KC_SHELL_APPEARANCE_PROPERTY - Name of the property that is true when the shell shares theme and language between the apps
 * @param KC_SHELL_SIGN_IN_PROPERTY - Name of the property that is true when the shell passes a sign-in on between the apps
 * @param KC_SHELL_OPEN_ITEM_PROPERTY - Name of the property that is true when the shell can jump to one entry of an app
 * @param KC_SHELL_OPEN_ITEM_FROM_PANEL_PROPERTY - The same for the chat panel: KC_SHELL_OPEN_ITEM_PROPERTY says nothing about it
 * @param KC_SHELL_PANEL_PATH - The address of the chat panel page, which the shell never lets the panel leave
 * @param KC_SHELL_FOLLOWS_MICROPHONE_PROPERTY - Name of the property that is true when the shell takes a microphone that is on along to the next bar
 * @param KC_SHELL_BAR_PATH - The address of the bar page
 * @param KC_SHELL_HOUSE_PROPERTY - Name of the property that is true while a house, the neutral place for the shared settings, is set up
 */
export const KC_SHELL_MARKER = '__KC_SHELL__';
export const KC_SHELL_CONTRACT_PROPERTY = 'contract';
export const KC_SHELL_MIN_CONTRACT = 1;
export const KC_SHELL_SWITCHES_ROLE_PROPERTY = 'switchesRole';
export const KC_SHELL_APPEARANCE_PROPERTY = 'appearance';
export const KC_SHELL_OPEN_ITEM_PROPERTY = 'openItem';
export const KC_SHELL_OPEN_ITEM_FROM_PANEL_PROPERTY = 'openItemFromPanel';
/** True on the bar and chat window of a frame whose client can show a named page in the frame's window without a role switch. */
export const KC_SHELL_SHOW_PAGE_PROPERTY = 'showPage';
export const KC_SHELL_SHOW_PATH = '/__shell/show';
export const KC_SHELL_PANEL_PATH = '/panel';
export const KC_SHELL_BAR_PATH = '/bar';
export const KC_SHELL_FOLLOWS_MICROPHONE_PROPERTY = 'followsMicrophone';
export const KC_SECTION_OPEN_PATH = '/__shell/open';
export const KC_SECTION_OPEN_ROLE_PARAM = 'role';
export const KC_SECTION_OPEN_PAGE_PARAM = 'page';
export const KC_SECTION_OPEN_TOP_PARAM = 'top';
export const KC_SHELL_SIGN_IN_PROPERTY = 'signIn';
export const KC_SHELL_HOUSE_PROPERTY = 'house';
/** True when the shell shows the apps in one frame and says which one is in front. */
export const KC_SHELL_CONFIRM_PROPERTY = 'confirm';
export const KC_SHELL_FRAME_PROPERTY = 'frame';
/** True on the bar and chat window of a frame that are one for all apps. */
export const KC_SHELL_ONE_BAR_PROPERTY = 'oneBar';
export const KC_SHELL_FRONT_PATH = '/__shell/front';
export const KC_SHELL_FRONT_ROLE_PARAM = 'role';
