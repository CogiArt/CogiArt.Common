// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads and writes the non-secret display preferences (theme, UI language) and whether the person signed out on a page (KcKeptSignOutService) in localStorage under the app's prefix
 * (KC_STORAGE_PREFIX + key). Every access is guarded: in a private window or with blocked site data the storage throws or is
 * missing, and the app must work without it. Only the listed keys can be used, so no page can store anything else in the browser.
 * concerns tells whether a storage event (a change made in another window) touches a key: the key itself changed, or the whole
 * storage was cleared.
 * @param key - One of the allowed preference keys, without the prefix
 * @param value - The value to store (a theme name or a language code, checked by the calling service)
 * @param event - A storage event of the window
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

  concerns(event: StorageEvent, key: KcStorageKey): boolean {
    try {
      return event.storageArea === globalThis.localStorage && (event.key === null || event.key === this.fullKey(key));
    } catch {
      return false;
    }
  }

  private fullKey(key: KcStorageKey): string {
    return `${this.prefix}${key}`;
  }
}
