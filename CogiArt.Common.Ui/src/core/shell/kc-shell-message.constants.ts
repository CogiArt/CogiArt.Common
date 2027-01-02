// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The words of the messages the client shell posts (contract 2).
 */
export const KcShellMessageType = {
  ROLES: 'roles',
  HANDOVER: 'handover',
  HANDOVER_COMMIT: 'handover-commit',
  HANDOVER_RESULT: 'handover-result',
  FOLDED: 'folded',
  OPEN: 'open',
  OPEN_RESULT: 'open-result',
  SWITCH_RESULT: 'switch-result',
  MICROPHONE: 'microphone',
  APPEARANCE: 'appearance',
  SIGN_IN_REQUEST: 'sign-in-request',
  SIGN_IN_RESULT: 'sign-in-result',
  SIGNED_OUT: 'signed-out',
  NAV: 'nav',
  NAV_OPEN: 'nav-open',
  FRONT: 'front',
  SHOW: 'show',
  SHOW_RESULT: 'show-result',
  CONFIRM_RESULT: 'confirm-result',
} as const;

export const KcShellRoleNames = { LISTEN: 'listen', WRITE: 'write', CONDUCT: 'conduct', RESEARCH: 'research' } as const;
export const KC_SHELL_HOME = 'home';
export const KcShellRoleState = { ANSWERS: 'answers', SILENT: 'silent' } as const;
export const KcShellHandOverMode = { SEND: 'send', MOVE: 'move' } as const;
export const KcShellHandOverStatus = { TAKEN: 'taken', REFUSED: 'refused' } as const;
export const KcShellOrigin = { TYPED: 'Typed', DICTATED: 'Dictated', FOREIGN: 'Foreign' } as const;
export const KcShellPage = { SETTINGS: 'settings', PROFILE: 'profile' } as const;
export const KC_SHELL_FAILED = 'failed';
export const KcShellShowStatus = { SHOWN: 'shown', REFUSED: 'refused' } as const;
export const KcShellSignInMode = { SILENT: 'silent', VISIBLE: 'visible' } as const;
export const KcShellSignInStatus = { DONE: 'done', SIGNED_OUT: 'signed-out', REFUSED: 'refused', FAILED: 'failed' } as const;
