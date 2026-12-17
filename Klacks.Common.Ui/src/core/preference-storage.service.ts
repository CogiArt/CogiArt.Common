// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads and writes the non-secret display preferences (theme, UI language) in localStorage under the app's prefix
 * (KC_STORAGE_PREFIX + key). Every access is guarded: in a private window or with blocked site data the storage throws or is
 * missing, and the app must work without it. Only the listed keys can be used, so no page can store anything else in the browser.
 * @param key - One of the allowed preference keys, without the prefix
 * @param value - The value to store (a theme name or a language code, checked by the calling service)
 */
import { inject, Injectable } from '@angular/core';
import { KcStorageKey } from './kc-storage-key.type';
import { KC_STORAGE_PREFIX } from './kc-tokens';

@Injectable({ providedIn: 'root' })
export class PreferenceStorageService {
  private readonly prefix = inject(KC_STORAGE_PREFIX);

  read(key: KcStorageKey): string | null {
    try {
      return globalThis.localStorage?.getItem(this.fullKey(key)) ?? null;
    } catch {
      return null;
    }
  }

  write(key: KcStorageKey, value: string): void {
    try {
      globalThis.localStorage?.setItem(this.fullKey(key), value);
    } catch {
      return;
    }
  }

  remove(key: KcStorageKey): void {
    try {
      globalThis.localStorage?.removeItem(this.fullKey(key));
    } catch {
      return;
    }
  }

  private fullKey(key: KcStorageKey): string {
    return `${this.prefix}${key}`;
  }
}
