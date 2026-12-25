// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The place of the bar dock of this app on this device, kept in the preference store (never on the server). moveTo changes the offset
 * while the owner drags or presses a key and stores nothing; commit stores it (the home place stores nothing at all); reset returns
 * to the default place and forgets the stored offset. The offset is what the owner chose, not what fits: a smaller window clamps the
 * bar on screen but keeps the chosen offset.
 * @param offset - The offset from the default place as the owner chose it
 */
import { inject, Injectable, signal } from '@angular/core';
import { PreferenceStorageService } from '../../core/preference-storage.service';
import { KcBarDockOffset } from './kc-bar-dock-offset.interface';
import { KC_BAR_DOCK_HOME, dockOffsetOf, dockOffsetValue, isBarDockHome } from './kc-bar-dock-position.helper';

@Injectable({ providedIn: 'root' })
export class KcBarDockPositionService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly current = signal<KcBarDockOffset>(dockOffsetOf(this.storage.read('assistant-bar-offset')));

  readonly offset = this.current.asReadonly();

  moveTo(offset: KcBarDockOffset): void {
    this.current.set(offset);
  }

  commit(): void {
    const offset = this.current();
    if (isBarDockHome(offset)) {
      this.storage.remove('assistant-bar-offset');
    } else {
      this.storage.write('assistant-bar-offset', dockOffsetValue(offset));
    }
  }

  reset(): void {
    this.current.set(KC_BAR_DOCK_HOME);
    this.storage.remove('assistant-bar-offset');
  }
}
