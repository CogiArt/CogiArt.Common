// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import * as barApi from './index';
import type {
  KcBarDictation,
  KcBarEscapeScopeName,
  KcBarForeignInsertion,
  KcBarForeignMode,
  KcBarMove,
  KcBarMoveStart,
  KcBarOrigin,
  KcBarPointer,
  KcBarRestoreMode,
  KcBarRoleName,
  KcBarRun,
  KcBarSubmission,
  KcBarTextChange,
  KcRoleGuess,
  KcRoleGuessReasonName,
  KcRoleState,
} from './index';

const INTENDED_RUNTIME_EXPORTS = [
  'KC_BAR_CIRCLE_DRAG_THRESHOLD',
  'KC_BAR_GRIP_STEP',
  'KC_BAR_ROLE_STYLES',
  'KC_HANDOVER_ID',
  'kcBarTexts',
  'kcCutText',
  'KC_PANEL_ESCAPE_KEY',
  'KC_PANEL_FOLLOW_THRESHOLD',
  'KcBarAboveDirective',
  'KcBarBelowDirective',
  'KcBarCircleComponent',
  'KcChatLineComponent',
  'KcBarComponent',
  'KcBarDockAboveDirective',
  'KcBarDockComponent',
  'KcBarDockContentDirective',
  'KcBarDockOverlayDirective',
  'KcBarEscapeScope',
  'KcBarFieldActionsDirective',
  'KcBarFieldDirective',
  'KcBarOrigin',
  'KcBarReplaceDirective',
  'KcBarRestore',
  'KcBarRole',
  'KcBarRunTracker',
  'KcBarSegmentsDirective',
  'KcBarStatusDirective',
  'KcBarTrailingDirective',
  'KcBarTranscriptDirective',
  'KcHandOverReasons',
  'KcHandOverResults',
  'KcHandOverService',
  'KcHandOverTargetService',
  'KcIconBrainComponent',
  'KcIconEarComponent',
  'KcIconMouthComponent',
  'KcPanelFrameComponent',
  'KcRoleGuessReason',
  'dictationOrigin',
  'guessRole',
  'KcIconEyeComponent',
];

describe('bar public api', () => {
  it('exports_exactly_the_intended_runtime_names', () => {
    expect(Object.keys(barApi).sort()).toEqual([...INTENDED_RUNTIME_EXPORTS].sort());
  });

  it('exports_the_types_apps_need', () => {
    const origin: KcBarOrigin = barApi.KcBarOrigin.DICTATED;
    const run: KcBarRun = { origin, text: 'a' };
    const dictation: KcBarDictation = { text: 'a', origin, beforeCleanup: null };
    const submission: KcBarSubmission = { runs: [run], text: 'a' };
    const move: KcBarMove = { dx: 0, dy: 0 };
    const moveStart: KcBarMoveStart = { clientX: 0, clientY: 0 };
    const pointer: KcBarPointer = { pointerId: 1, clientX: 0, clientY: 0, cancelled: false };
    const insertion: KcBarForeignInsertion = { before: '', inserted: '', after: '', beforeRuns: [run], afterRuns: [] };
    const textChange: KcBarTextChange = { text: 'a', runs: [run] };
    const foreign: KcBarForeignMode = 'divert';
    const restore: KcBarRestoreMode = barApi.KcBarRestore.ALWAYS;
    const role: KcBarRoleName = barApi.KcBarRole.LISTEN;
    const scope: KcBarEscapeScopeName = barApi.KcBarEscapeScope.DOCUMENT;

    const reason: KcRoleGuessReasonName = barApi.KcRoleGuessReason.ACT;
    const roleState: KcRoleState = { current: role, locked: false, manual: null, atSend: true };
    const guess: KcRoleGuess = barApi.guessRole([run], roleState, [role]);

    expect([reason, roleState, guess, dictation, submission, move, moveStart, pointer, insertion, textChange, foreign, restore, role, scope]).toHaveLength(14);
  });
});
