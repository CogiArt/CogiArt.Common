// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Texts the device card shows but every app words itself, because they name the app's own client and say what a paired device can do
 * with the app's data; each app's language files must contain them (check with missingRequiredAppKeys). Optional per scope:
 * devices.scope-name.<scope>, the app's word for a scope.
 */
export const DEVICES_REQUIRED_APP_KEYS: readonly string[] = ['devices.app.client-name', 'devices.app.scope-explanation'];
