// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether the bar dock of this app is folded to its round button on this device. Only the folded state is stored.
 * @param collapsed - The dock is folded to the round button
 */
import { inject, Injectable, signal } from '@angular/core';
import { PreferenceStorageService } from '../../core/preference-storage.service';
import { KcBarDock } from './kc-bar-dock.constants';

@Injectable({ providedIn: 'root' })
export class KcBarDockCollapseService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly state = signal(this.storage.read('assistant-bar-collapsed') === KcBarDock.COLLAPSED_MARK);

  readonly collapsed = this.state.asReadonly();

  collapse(): void {
    this.state.set(true);
    this.storage.write('assistant-bar-collapsed', KcBarDock.COLLAPSED_MARK);
  }

  expand(): void {
    this.state.set(false);
    this.storage.remove('assistant-bar-collapsed');
  }
}
