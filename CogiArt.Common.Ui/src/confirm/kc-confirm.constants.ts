// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The path of the confirmation page, for the app's route. */
export const KC_CONFIRM_PAGE_PATH = 'modal/confirm';
export const KC_CONFIRM_ADDRESS = `/${KC_CONFIRM_PAGE_PATH}`;

/** How long the page has to be in front without a break before a yes counts. */
export const KC_CONFIRM_ARM_MS = 1000;

export const KC_CONFIRM_VALUE = /^[A-Za-z0-9_-]{1,128}$/;
export const KC_CONFIRM_API_PATH = '/common/confirm/';
/** Names the language the page shows, so that the server words title and text in the same one. */
export const KC_CONFIRM_LANGUAGE_HEADER = 'X-Kc-Language';
export const KC_SHELL_CONFIRM_HEIGHT_PATH = '/__shell/confirm-height';
export const KC_SHELL_CONFIRM_END_PATH = '/__shell/confirm-end';
