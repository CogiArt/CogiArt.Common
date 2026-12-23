// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The AppLink routes below the app's API base (KC_API_BASE).
 */
export const AppLinkRoutes = {
  APPLY: '/app-link/source/apply',
  CLIENTS: '/app-link/clients',
  CODES: '/app-link/codes',
  PICTURE: '/app-link/source/picture',
  PREVIEW: '/app-link/source/preview',
  REFRESH: '/app-link/source/refresh',
  SOURCE: '/app-link/source',
} as const;

export const appLinkClientRoute = (clientId: string): string => `${AppLinkRoutes.CLIENTS}/${encodeURIComponent(clientId)}`;
