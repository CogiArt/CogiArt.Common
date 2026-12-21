// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n keys of a device audit row: the text of each kind the API names, the "other" text for a kind the library does not know, and
 * the address texts (the API only says whether the address was the device's last one or another, never the address itself).
 */
import { DeviceEventAddress } from './device-event-address.type';
import { DeviceEventKind } from './device-event-kind.type';

export const DEVICE_EVENT_KIND_KEYS: Readonly<Record<DeviceEventKind, string>> = {
  Paired: 'devices.events.kind.paired',
  Renamed: 'devices.events.kind.renamed',
  Revoked: 'devices.events.kind.revoked',
  SelfRevoked: 'devices.events.kind.self-revoked',
  RevokedWithSessions: 'devices.events.kind.revoked-with-sessions',
  CodeBurnt: 'devices.events.kind.code-burnt',
  CodeCreated: 'devices.events.kind.code-created',
  CodeCancelled: 'devices.events.kind.code-cancelled',
};
export const DEVICE_EVENT_OTHER_KIND_KEY = 'devices.events.kind.other';
export const DEVICE_EVENT_ADDRESS_KEYS: Readonly<Record<DeviceEventAddress, string>> = {
  Same: 'devices.events.address.same',
  Other: 'devices.events.address.other',
};
