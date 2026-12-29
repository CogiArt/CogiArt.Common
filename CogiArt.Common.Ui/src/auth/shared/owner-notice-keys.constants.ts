// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The texts of a notice by the kind the API names: what happened and what to do when it was not the owner, and, where an app can do
 * it, the place that leads there with the label of the way. A kind that is missing here (an API newer than the page) gets
 * OWNER_NOTICE_OTHER_KEYS.
 */
import { OwnerNoticeKeys } from './owner-notice-keys.interface';

const TO_CONNECTION = 'auth.notices.to-connection';

export const OWNER_NOTICE_KEYS: Readonly<Record<string, OwnerNoticeKeys>> = {
  AppConnected: { what: 'auth.notices.app-connected', act: 'auth.notices.app-connected-act', place: 'linkClients', way: TO_CONNECTION },
  ConnectedToHouse: { what: 'auth.notices.connected-to-house', act: 'auth.notices.connected-to-house-act', actBehindWindow: 'auth.notices.connected-to-house-act-view', actOnOwnPage: 'auth.notices.connected-to-house-act-own-page', place: 'linkSource', way: TO_CONNECTION },
  AiAddressChanged: {
    what: 'auth.notices.ai-address-changed',
    act: 'auth.notices.ai-address-changed-act',
    place: 'linkSource',
    way: 'auth.notices.to-ai',
  },
  HouseCredentialsChanged: {
    what: 'auth.notices.house-credentials-changed',
    act: 'auth.notices.house-credentials-changed-act',
    place: 'linkSource',
    way: TO_CONNECTION,
  },
  HouseUnreachable: { what: 'auth.notices.house-unreachable', act: 'auth.notices.house-unreachable-act' },
  HouseReachableAgain: { what: 'auth.notices.house-reachable-again', act: 'auth.notices.house-reachable-again-act' },
  HouseLinkEnded: { what: 'auth.notices.house-link-ended', act: 'auth.notices.house-link-ended-act' },
  HouseCredentialsNotNamed: { what: 'auth.notices.house-credentials-not-named', act: 'auth.notices.house-credentials-not-named-act' },
  PasskeyAdded: { what: 'auth.notices.passkey-added', act: 'auth.notices.passkey-added-act' },
  PasskeyRemoved: { what: 'auth.notices.passkey-removed', act: 'auth.notices.passkey-removed-act' },
  ConversationRetentionShortened: {
    what: 'auth.notices.conversation-retention-shortened',
    act: 'auth.notices.conversation-retention-shortened-act',
  },
  PasswordChanged: { what: 'auth.notices.password-changed', act: 'auth.notices.password-changed-act', whatMore: 'auth.notices.password-changed-more' },
  AuthenticatorChanged: { what: 'auth.notices.authenticator-changed', act: 'auth.notices.authenticator-changed-act', whatMore: 'auth.notices.authenticator-changed-more' },
  RecoveryCodesRenewed: { what: 'auth.notices.recovery-codes-renewed', act: 'auth.notices.recovery-codes-renewed-act', whatMore: 'auth.notices.recovery-codes-renewed-more' },
  EmergencyLinkCreated: { what: 'auth.notices.emergency-link-created', act: 'auth.notices.emergency-link-created-act', whatMore: 'auth.notices.emergency-link-created-more' },
  EmergencyLinkUsed: { what: 'auth.notices.emergency-link-used', act: 'auth.notices.emergency-link-used-act', whatMore: 'auth.notices.emergency-link-used-more' },
};

export const OWNER_NOTICE_OTHER_KEYS: OwnerNoticeKeys = { what: 'auth.notices.other', act: 'auth.notices.other-act' };
