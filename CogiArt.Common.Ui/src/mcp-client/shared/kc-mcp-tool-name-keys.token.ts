// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The app's own names for the tools of the apps it knows: the i18n key by the tool's name. The tool list shows such a name only for a
 * tool the API marks as one of a known app; every other tool keeps the name it gives itself, in quotation marks.
 */
import { InjectionToken } from '@angular/core';

export const KC_MCP_TOOL_NAME_KEYS = new InjectionToken<Readonly<Record<string, string>>>('KC_MCP_TOOL_NAME_KEYS');
