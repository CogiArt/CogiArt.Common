// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Limits, deadlines and reserved addresses of the hand-over of bar text (shell contract 2).
 */
export const KC_HANDOVER_PATH = '/bar/__handover';
export const KC_SWITCH_PATH = '/bar/__switch';
export const KC_SWITCH_TO_PARAM = 'to';
export const KC_HANDOVER_RESULT_PATH = '/bar/__handover-result';
export const KC_HANDOVER_ID_PARAM = 'id';
export const KC_HANDOVER_STATUS_PARAM = 'status';
export const KC_HANDOVER_REASON_PARAM = 'reason';
export const KC_HANDOVER_MAX_UNITS = 60000;
export const KC_HANDOVER_MAX_RUNS = 2000;
export const KC_HANDOVER_MAX_ADDRESS = 1500000;
export const KC_HANDOVER_RESULT_TIMEOUT_MS = 25000;
export const KC_HANDOVER_COMMIT_TIMEOUT_MS = 5000;
export const KC_HANDOVER_DICTATION_TIMEOUT_MS = 30000;
export const KC_FAILURE_DETAIL_SUFFIX = '-detail';
