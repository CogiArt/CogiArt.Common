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
} as const;

export const KcShellRoleNames = { LISTEN: 'listen', WRITE: 'write', CONDUCT: 'conduct' } as const;
export const KcShellRoleState = { ANSWERS: 'answers', SILENT: 'silent' } as const;
export const KcShellHandOverMode = { SEND: 'send', MOVE: 'move' } as const;
export const KcShellHandOverStatus = { TAKEN: 'taken', REFUSED: 'refused' } as const;
export const KcShellOrigin = { TYPED: 'Typed', DICTATED: 'Dictated', FOREIGN: 'Foreign' } as const;
export const KcShellPage = { SETTINGS: 'settings', PROFILE: 'profile' } as const;
export const KC_SHELL_OPEN_FAILED = 'failed';
export const KC_SHELL_SWITCH_FAILED = 'failed';
