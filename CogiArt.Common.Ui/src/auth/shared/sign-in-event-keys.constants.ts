// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n keys of the values of a sign-in log row, by the numbers of the API's lists (kind, outcome, method, platform, browser). A
 * number the library does not know (an app's own kind from 20 on) shows the "other" text.
 */
export const SIGN_IN_EVENT_KIND_KEYS: readonly string[] = [
  'auth.log.kind.sign-in',
  'auth.log.kind.setup',
  'auth.log.kind.password-change',
  'auth.log.kind.sign-out',
  'auth.log.kind.device-sign-out',
  'auth.log.kind.sign-out-everywhere',
  'auth.log.kind.address-locked',
  'auth.log.kind.password-path-locked',
  'auth.log.kind.recovery-path-locked',
  'auth.log.kind.password-change-locked',
  'auth.log.kind.sign-in-reset',
  'auth.log.kind.totp-enabled',
  'auth.log.kind.totp-disabled',
  'auth.log.kind.recovery-codes-renewed',
  'auth.log.kind.step-up',
  'auth.log.kind.step-up-locked',
  'auth.log.kind.second-factor-refused',
  'auth.log.kind.passkey-added',
  'auth.log.kind.passkey-removed',
  'auth.log.kind.locks-lifted',
];
export const SIGN_IN_EVENT_APP_CONNECTED_KIND = 10000;
export const SIGN_IN_EVENT_APP_CONNECTED_KEY = 'auth.log.kind.app-connected';
export const SIGN_IN_EVENT_ACTION_CONFIRMED_KIND = 10001;
export const SIGN_IN_EVENT_ACTION_CONFIRMED_KEY = 'auth.log.kind.action-confirmed';
export const SIGN_IN_EVENT_AI_SETTING_CHANGED_KIND = 10002;
export const SIGN_IN_EVENT_AI_SETTING_CHANGED_KEY = 'auth.log.kind.ai-setting-changed';
export const SIGN_IN_EVENT_CLOUD_CONSENT_KIND = 10003;
export const SIGN_IN_EVENT_CLOUD_CONSENT_KEY = 'auth.log.kind.cloud-consent';
export const SIGN_IN_EVENT_AI_ADDRESS_CHANGED_KIND = 10004;
export const SIGN_IN_EVENT_AI_ADDRESS_CHANGED_KEY = 'auth.log.kind.ai-address-changed';
export const SIGN_IN_EVENT_EMERGENCY_LINK_CREATED_KIND = 10005;
export const SIGN_IN_EVENT_EMERGENCY_LINK_CREATED_KEY = 'auth.log.kind.emergency-link-created';
export const SIGN_IN_EVENT_EMERGENCY_LINK_USED_KIND = 10006;
export const SIGN_IN_EVENT_EMERGENCY_LINK_USED_KEY = 'auth.log.kind.emergency-link-used';
export const SIGN_IN_EVENT_SIGN_IN_TAKEN_OVER_KIND = 10007;
export const SIGN_IN_EVENT_SIGN_IN_TAKEN_OVER_KEY = 'auth.log.kind.sign-in-taken-over';
/** A notice that was closed and had no row of its own: the base plus the number of the notice's kind. */
export const SIGN_IN_EVENT_NOTICE_READ_KIND = 10100;
export const SIGN_IN_EVENT_NOTICE_READ_KEYS: Readonly<Record<number, string>> = {
  10101: 'auth.log.kind.read-connected-to-house',
  10103: 'auth.log.kind.read-house-credentials-changed',
  10104: 'auth.log.kind.read-house-unreachable',
  10105: 'auth.log.kind.read-house-reachable-again',
  10106: 'auth.log.kind.read-house-link-ended',
  10107: 'auth.log.kind.read-house-credentials-not-named',
  10110: 'auth.log.kind.read-conversation-retention-shortened-no-days',
  10114: 'auth.log.kind.read-emergency-link-created',
  10115: 'auth.log.kind.read-emergency-link-used',
};
/** The same for a shorter time for keeping conversations: the base plus the chosen days. */
export const SIGN_IN_EVENT_SHORTER_RETENTION_READ_KIND = 11000;
export const SIGN_IN_EVENT_SHORTER_RETENTION_READ_END = 12000;
export const SIGN_IN_EVENT_SHORTER_RETENTION_READ_KEY = 'auth.log.kind.read-conversation-retention-shortened';
export const SIGN_IN_EVENT_OTHER_KIND_KEY = 'auth.log.kind.other';
export const SIGN_IN_EVENT_OUTCOME_KEYS: readonly string[] = ['auth.log.outcome.succeeded', 'auth.log.outcome.failed'];
export const SIGN_IN_EVENT_METHOD_KEYS: readonly string[] = [
  'auth.log.method.password',
  'auth.log.method.password-totp',
  'auth.log.method.password-recovery-code',
  'auth.log.method.passkey',
];
export const SIGN_IN_EVENT_EMERGENCY_LINK_METHOD = 5;
export const SIGN_IN_EVENT_EMERGENCY_LINK_METHOD_KEY = 'auth.log.method.emergency-link';
export const SIGN_IN_EVENT_PLATFORMS: readonly string[] = ['', 'iPhone', 'iPad', 'Android', 'Windows', 'macOS', 'Linux'];
export const SIGN_IN_EVENT_BROWSERS: readonly string[] = ['', 'Safari', 'Chrome', 'Edge', 'Firefox'];
export const SIGN_IN_EVENT_UNKNOWN_DEVICE_KEY = 'auth.log.device-unknown';