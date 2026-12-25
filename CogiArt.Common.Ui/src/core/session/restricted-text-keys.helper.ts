// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The texts about a restricted session, by the kind of the session: each names the reason and the place that apply to it.
 */
import { kcSessionKind } from './kc-session-kind.state';
import { KcSessionKind } from './kc-session-kind.type';

export const RECOVERY_RESTRICTED_ERROR_KEY = 'errors.recovery-restricted';

const ERROR_KEYS: Readonly<Record<KcSessionKind, string>> = {
  Own: RECOVERY_RESTRICTED_ERROR_KEY,
  House: 'errors.recovery-restricted-house',
  EmergencyLink: 'errors.recovery-restricted-emergency-link',
};

const BANNER_KEYS: Readonly<Record<KcSessionKind, string>> = {
  Own: 'frame.session-restricted',
  House: 'frame.session-restricted',
  EmergencyLink: 'frame.session-restricted-emergency-link',
};

/** The text of a refusal of the recovery restriction. */
export function restrictedErrorKey(): string {
  return ERROR_KEYS[kcSessionKind()];
}

/** The text of the line above the pages of a restricted session. */
export function restrictedBannerKey(): string {
  return BANNER_KEYS[kcSessionKind()];
}
