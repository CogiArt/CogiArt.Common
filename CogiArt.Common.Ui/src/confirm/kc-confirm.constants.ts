// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The path of the confirmation page, for the app's route. */
export const KC_CONFIRM_PAGE_PATH = 'modal/confirm';
export const KC_CONFIRM_ADDRESS = `/${KC_CONFIRM_PAGE_PATH}`;

/** How long the page has to be in front without a break before a yes counts. */
export const KC_CONFIRM_ARM_MS = 1000;

export const KC_CONFIRM_VALUE = /^[A-Za-z0-9_-]{1,128}$/;
/** Set by the client, only with window=1, where it wants the page to bring its own head; every height then carries it too. */
export const KC_CONFIRM_HEAD_PARAMETER = 'head';
export const KC_CONFIRM_HEAD_VALUE = '1';
/** How long a read may take before the page says it could not load. */
export const KC_CONFIRM_LOAD_LIMIT_MS = 10_000;
/** How long closing stays off while the yes is on its way; closed after that, nobody knows how it ended. */
export const KC_CONFIRM_STUCK_MS = 10_000;
/** Marks the confirmation page as a whole page of the browser; without it the page is a small window. */
export const KC_CONFIRM_WHOLE_PARAMETER = 'whole';
export const KC_CONFIRM_WHOLE_VALUE = '1';
/** The query of the sign-in page that names where it leads afterwards. */
export const KC_CONFIRM_RETURN_PARAMETER = 'returnUrl';
/** Marks the address the sign-in leads back to; a confirmation page that carries it goes to no sign-in again. */
export const KC_CONFIRM_BACK_PARAMETER = 'back';
export const KC_CONFIRM_BACK_VALUE = '1';
/** The height the client window is asked to take for the sign-in page. */
export const KC_CONFIRM_SIGN_IN_HEIGHT = 560;
/** How long the client has to take the height before the page goes to the sign-in; a second navigation at once would replace it. */
export const KC_CONFIRM_SIGN_IN_WAIT_MS = 200;
export const KC_CONFIRM_API_PATH = '/common/confirm/';
/** Names the language the page shows, so that the server words title and text in the same one. */
export const KC_CONFIRM_LANGUAGE_HEADER = 'X-Kc-Language';
export const KC_SHELL_CONFIRM_HEIGHT_PATH = '/__shell/confirm-height';
export const KC_SHELL_CONFIRM_END_PATH = '/__shell/confirm-end';
