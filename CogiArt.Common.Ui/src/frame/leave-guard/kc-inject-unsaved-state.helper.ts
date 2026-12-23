// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one answer to "would leaving lose something": the reports of the shown cards together with KC_SECTIONS_CONFIG.hasUnsavedInput
 * of the app. Call it in an injection context; the returned function answers 'once' (a value that cannot be shown again), 'input'
 * or null.
 */
import { inject } from '@angular/core';
import { KcUnsavedInputService } from '../../core';
import { KC_SECTIONS_CONFIG } from '../app-sections/kc-sections-config.token';
import { KcUnsavedState } from './kc-unsaved-state.type';

export function injectKcUnsavedState(): () => KcUnsavedState | null {
  const cards = inject(KcUnsavedInputService);
  const config = inject(KC_SECTIONS_CONFIG);
  return () => {
    if (cards.hasOnceValue()) return 'once';
    return cards.hasUnsavedInput() || config.hasUnsavedInput?.() === true ? 'input' : null;
  };
}
