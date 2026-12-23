// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text of each reason a hand-over did not happen. Most texts name the other app; without a name the general text is used.
 */
import { KcHandOverReasons } from './kc-hand-over-reason.constants';
import { KcHandOverReason } from './kc-hand-over-reason.type';

export const KC_HANDOVER_NAMELESS_KEY = 'bar.handover-not-handed-over';
export const KC_HANDOVER_NAMELESS_REASONS: ReadonlySet<KcHandOverReason> = new Set<KcHandOverReason>([
  KcHandOverReasons.TOO_LONG,
  KcHandOverReasons.SPEECH_TIMEOUT,
  KcHandOverReasons.SPEECH_FAILED,
]);

export const KC_HANDOVER_FAILURE_KEYS: Readonly<Record<KcHandOverReason, string>> = {
  'not-front': 'bar.handover-not-front',
  invalid: 'bar.handover-invalid',
  duplicate: 'bar.handover-duplicate',
  'too-long': 'bar.handover-too-long',
  busy: 'bar.handover-busy',
  'not-allowed': 'bar.handover-not-allowed',
  unavailable: 'bar.handover-unavailable',
  'old-page': 'bar.handover-old-page',
  timeout: 'bar.handover-timeout',
  'signed-out': 'bar.handover-signed-out',
  'not-ready': 'bar.handover-not-ready',
  'speech-timeout': 'bar.handover-speech-timeout',
  'speech-failed': 'bar.handover-speech-failed',
  failed: 'bar.handover-failed',
};
