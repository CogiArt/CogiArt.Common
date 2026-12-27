// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarOrigin as KcBarOriginValues } from './provenance/kc-bar-origin.constants';
import type { KcBarOrigin as KcBarOriginUnion } from './provenance/kc-bar-origin.type';

export const KcBarOrigin = KcBarOriginValues;
export type KcBarOrigin = KcBarOriginUnion;

export { dictationOrigin } from './provenance/dictation-origin.helper';
export type { KcBarRun } from './provenance/kc-bar-run.interface';
export { KcBarRunTracker } from './provenance/kc-bar-run-tracker';

export { KcBarFieldDirective } from './field/kc-bar-field.directive';
export type { KcBarForeignInsertion } from './field/kc-bar-foreign-insertion.interface';
export type { KcBarTextChange } from './field/kc-bar-text-change.interface';
export type { KcBarForeignMode } from './field/kc-bar-foreign-mode.type';
export { KcBarRestore } from './field/kc-bar-restore.constants';
export type { KcBarRestoreMode } from './field/kc-bar-restore-mode.type';

export { KcBarComponent } from './kc-bar.component';
export type { KcBarButton, KcBarCommand, KcBarContent, KcBarFieldHints, KcBarItem, KcBarPlace, KcBarReplacement, KcBarStatus } from './content/kc-bar-content.interface';
export { kcBarTexts } from './content/kc-bar-texts.helper';
export { kcCutText } from './kc-bar-cut-text.helper';
export { KcBarCircleComponent } from './kc-bar-circle.component';
export { KC_BAR_CIRCLE_DRAG_THRESHOLD } from './kc-bar-circle.constants';
export { KC_BAR_GRIP_STEP, KcBarEscapeScope } from './kc-bar.constants';
export type { KcBarEscapeScopeName } from './kc-bar-escape-scope.type';
export { KC_BAR_ROLE_STYLES, KcBarRole } from './kc-bar-role.constants';
export { KcIconBrainComponent } from './icons/kc-icon-brain.component';
export { KcIconEarComponent } from './icons/kc-icon-ear.component';
export { KcIconEyeComponent } from './icons/kc-icon-eye.component';
export { KcIconMouthComponent } from './icons/kc-icon-mouth.component';
export type { KcBarRoleName } from './kc-bar-role.type';
export type { KcBarDictation } from './kc-bar-dictation.interface';
export type { KcBarMove } from './kc-bar-move.interface';
export type { KcBarMoveStart } from './kc-bar-move-start.interface';
export type { KcBarPointer } from './kc-bar-pointer.interface';
export type { KcBarSubmission } from './kc-bar-submission.interface';

export { KcBarAboveDirective } from './kc-bar-above.directive';
export { KcBarBelowDirective } from './kc-bar-below.directive';
export { KcBarFieldActionsDirective } from './kc-bar-field-actions.directive';
export { KcBarReplaceDirective } from './kc-bar-replace.directive';
export { KcBarSegmentsDirective } from './kc-bar-segments.directive';
export { KcBarStatusDirective } from './kc-bar-status.directive';
export { KcBarTrailingDirective } from './kc-bar-trailing.directive';
export { KcBarTranscriptDirective } from './kc-bar-transcript.directive';

export { KcBarDockComponent } from './dock/kc-bar-dock.component';
export { KcBarDockContentDirective } from './dock/kc-bar-dock-content.directive';
export { KcBarDockAboveDirective } from './dock/kc-bar-dock-above.directive';
export { KcBarDockOverlayDirective } from './dock/kc-bar-dock-overlay.directive';
export type { KcBarDockSide } from './dock/kc-bar-dock-side.type';

export { KcChatLineComponent } from './chat/kc-chat-line.component';

export { KcPanelFrameComponent } from './panel/kc-panel-frame.component';
export { KC_PANEL_ESCAPE_KEY, KC_PANEL_FOLLOW_THRESHOLD } from './panel/kc-panel-frame.constants';

export { guessRole } from './role-guess/guess-role.helper';
export { KcRoleGuessReason } from './role-guess/kc-role-guess-reason.constants';
export type { KcRoleGuessReason as KcRoleGuessReasonName } from './role-guess/kc-role-guess-reason.type';
export type { KcRoleGuess } from './role-guess/kc-role-guess.interface';
export type { KcRoleState } from './role-guess/kc-role-state.interface';

export { KcHandOverService } from './handover/kc-hand-over.service';
export { KcHandOverTargetService } from './handover/kc-hand-over-target.service';
export { KC_HANDOVER_ID } from './handover/kc-hand-over-id.token';
export type { KcHandOver } from './handover/kc-hand-over.interface';
export type { KcHandOverOutcome } from './handover/kc-hand-over-outcome.type';
export { KcHandOverReasons, KcHandOverResults } from './handover/kc-hand-over-reason.constants';
export type { KcHandOverReason } from './handover/kc-hand-over-reason.type';
export type { KcHandOverReceiver } from './handover/kc-hand-over-receiver.interface';
export type { KcHandOverRefusal } from './handover/kc-hand-over-refusal.type';
export type { KcHandOverSource } from './handover/kc-hand-over-source.interface';
