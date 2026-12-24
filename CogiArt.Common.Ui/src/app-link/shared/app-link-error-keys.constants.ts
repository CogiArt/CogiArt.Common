// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n keys of the refusals of the AppLink routes, by the title of their problem details, and the card's own texts.
 */
import { PROVIDER_SETTINGS_LOCKED_KEY, PROVIDER_SETTINGS_LOCKED_TITLE } from '../../llm/shared/provider-lock-error-key.helper';

export const APP_LINK_TITLE_KEYS: Readonly<Record<string, string>> = {
  appLinkSettingsLocked: 'app-link.error.settings-locked',
  appLinkIsLinked: 'app-link.error.is-linked',
  appLinkAlreadyConnected: 'app-link.error.already-connected',
  appLinkCodeNotValid: 'app-link.error.code-not-valid',
  appLinkCodeRefused: 'app-link.error.code-refused',
  appLinkSourceUnreachable: 'app-link.error.source-unreachable',
  appLinkSourceAnswerNotValid: 'app-link.error.source-answer-not-valid',
  appLinkNotConnected: 'app-link.error.not-connected',
  appLinkPreviewOutdated: 'app-link.error.preview-outdated',
  appLinkBusy: 'app-link.error.busy',
  appLinkApplyFailed: 'app-link.error.apply-failed',
  [PROVIDER_SETTINGS_LOCKED_TITLE]: PROVIDER_SETTINGS_LOCKED_KEY,
};

/** The value of the problem field "code" when the owner's sign-in changed while a link code was being created. */
export const ACCESS_DATA_MOVED_CODE = 'access-data-moved';
export const APP_LINK_ACCESS_DATA_MOVED_KEY = 'app-link.error.access-data-moved';
export const APP_LINK_NOT_CONNECTED_KEY = 'app-link.error.not-connected';
export const APP_LINK_PREVIEW_OUTDATED_KEY = 'app-link.error.preview-outdated';
export const APP_LINK_ALREADY_CONNECTED_KEY = 'app-link.error.already-connected';
export const APP_LINK_CODE_MISSING_KEY = 'app-link.error.code-missing';
export const APP_LINK_CLIENT_GONE_KEY = 'app-link.error.client-gone';
