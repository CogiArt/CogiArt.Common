// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The Devices routes below the app's API base (KC_API_BASE), and the route of one device (the id is URL-encoded as one path segment).
 */
export const DevicesRoutes = {
  SETTINGS: '/devices/settings',
  DEVICES: '/devices',
  PAIRING_CODE: '/devices/pairing-code',
  EVENTS: '/devices/events',
} as const;

export const deviceRoute = (deviceId: string): string => `${DevicesRoutes.DEVICES}/${encodeURIComponent(deviceId)}`;
