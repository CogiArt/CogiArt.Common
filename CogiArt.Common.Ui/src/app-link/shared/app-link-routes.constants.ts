// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The AppLink routes below the app's API base (KC_API_BASE).
 */
export const AppLinkRoutes = {
  APPLY: '/app-link/source/apply',
  CLIENTS: '/app-link/clients',
  CODES: '/app-link/codes',
  DEFAULT: '/app-link/source/default',
  CONFIRM_HOST: '/app-link/source/confirm-host',
  PICTURE: '/app-link/source/picture',
  PREVIEW: '/app-link/source/preview',
  REFRESH: '/app-link/source/refresh',
  SOURCE: '/app-link/source',
} as const;

/** The section every link has; a code for it alone shares no other settings. */
export const APP_LINK_BASE_SECTIONS: readonly string[] = ['ai-providers'];

/** The section of the speech input settings. */
export const APP_LINK_SPEECH_SECTION = 'speech';

export const appLinkClientRoute = (clientId: string): string => `${AppLinkRoutes.CLIENTS}/${encodeURIComponent(clientId)}`;

export const appLinkSharedSettingsRoute = (clientId: string): string => `${appLinkClientRoute(clientId)}/shared-settings`;

export const appLinkMaskingRoute = (clientId: string): string => `${appLinkClientRoute(clientId)}/masking`;

export const appLinkSignInRoute = (clientId: string): string => `${appLinkClientRoute(clientId)}/sign-in`;
