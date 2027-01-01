// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Remembers in the browser that the person signed out on a page of this app, so that a document loaded later does not sign them in
 * again silently while the house still has a session. It keeps that one fact under the app's prefix and takes no value, so nothing else can
 * be stored through it. Where the browser keeps nothing or the app names no prefix, stands answers false and the lock lives only as long as the document.
 * @param keep - The person signs out on a page
 * @param forget - They signed in or asked for it; a sign-out that failed forgets nothing, for the session may have ended all the same
 * @param stands - No silent sign-in may be asked for
 */
import { inject, Injectable } from '@angular/core';
import { KcStorageKey } from '../kc-storage-key.type';
import { KC_STORAGE_PREFIX } from '../kc-tokens';
import { PreferenceStorageService } from '../preference-storage.service';

const KEPT_KEY: KcStorageKey = 'signed-out-by-person';
const KEPT = '1';

@Injectable({ providedIn: 'root' })
export class KcKeptSignOutService {
  private readonly storage = inject(KC_STORAGE_PREFIX, { optional: true }) === null ? null : inject(PreferenceStorageService);

  keep(): void {
    this.storage?.write(KEPT_KEY, KEPT);
  }

  forget(): void {
    this.storage?.remove(KEPT_KEY);
  }

  stands(): boolean {
    return (this.storage?.read(KEPT_KEY) ?? null) !== null;
  }
}
