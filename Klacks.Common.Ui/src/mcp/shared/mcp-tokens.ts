// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * KC_MCP_PUBLIC_BASE_URL - the public address of the app (scheme, host, port, no trailing slash) that an external AI tool reaches;
 * the connection examples of the token card are built from it and the route of the MCP endpoint. Without it the address of the
 * page (window.location.origin) is used.
 */
import { InjectionToken } from '@angular/core';

export const KC_MCP_PUBLIC_BASE_URL = new InjectionToken<string>('KC_MCP_PUBLIC_BASE_URL', {
  providedIn: 'root',
  factory: () => window.location.origin,
});
