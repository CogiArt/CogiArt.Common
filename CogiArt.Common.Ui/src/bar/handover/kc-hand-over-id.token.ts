// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes the lower-case UUID of one hand-over attempt; it also works where crypto.randomUUID is missing (plain http to another computer).
 */
import { InjectionToken } from '@angular/core';

const UUID_BYTES = 16;
const HEX_RADIX = 16;
const HEX_WIDTH = 2;
const GROUP_SEPARATOR = '-';
const VERSION_MASK = 0x0f;
const VERSION_4 = 0x40;
const VARIANT_MASK = 0x3f;
const VARIANT_RFC = 0x80;
const VERSION_BYTE = 6;
const VARIANT_BYTE = 8;
const GROUP_ENDS: readonly number[] = [4, 6, 8, 10];

function randomId(): string {
  if (typeof crypto.randomUUID === 'function') return crypto.randomUUID();
  const bytes = crypto.getRandomValues(new Uint8Array(UUID_BYTES));
  bytes[VERSION_BYTE] = (bytes[VERSION_BYTE] & VERSION_MASK) | VERSION_4;
  bytes[VARIANT_BYTE] = (bytes[VARIANT_BYTE] & VARIANT_MASK) | VARIANT_RFC;
  return [...bytes].map((byte, index) => (GROUP_ENDS.includes(index) ? GROUP_SEPARATOR : '') + byte.toString(HEX_RADIX).padStart(HEX_WIDTH, '0')).join('');
}

export const KC_HANDOVER_ID = new InjectionToken<() => string>('KC_HANDOVER_ID', { providedIn: 'root', factory: () => randomId });
