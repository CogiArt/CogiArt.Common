// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Contract 2 of the client shell on the page side: the lowest contract that carries messages, the reserved addresses a page
 * loads to reach the shell (the shell cancels these navigations) and the delay before the page says that it listens, so that
 * this navigation does not replace a ready signal the app sends in the same task.
 */
export const KC_SHELL_MESSAGE_CONTRACT = 2;
export const KC_SHELL_PROTOCOL = 2;
export const KC_SHELL_LISTEN_PATH = '/__shell/listen?contract=2';
export const KC_SHELL_ROLES_PATH = '/__shell/roles';
export const KC_SHELL_APPEARANCE_PATH = '/__shell/appearance';
export const KC_SHELL_SIGN_IN_PATH = '/__shell/sign-in';
export const KC_SHELL_SIGN_IN_RESULT_PATH = '/__shell/sign-in-result';
export const KC_SHELL_SIGNED_OUT_PATH = '/__shell/signed-out';
export const KC_SHELL_MICROPHONE_PATH = '/__shell/microphone';
export const KC_SHELL_STATE_PARAM = 'state';
export const KC_SHELL_STATE_ON = 'on';
export const KC_SHELL_STATE_OFF = 'off';
export const KC_SHELL_STATE_NONE = 'none';
export const KC_SHELL_MODE_PARAM = 'mode';
export const KC_SHELL_REF_PARAM = 'ref';
export const KC_SHELL_STATUS_PARAM = 'status';
export const KC_SHELL_DONE_PARAM = 'done';
export const KC_SHELL_LISTEN_DELAY_MS = 250;
export const KC_SHELL_MESSAGE_EVENT = 'message';
