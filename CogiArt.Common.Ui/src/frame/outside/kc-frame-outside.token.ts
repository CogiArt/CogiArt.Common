// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { InjectionToken } from '@angular/core';
import { KcFrameAction, KcFrameConfirm, KcFrameShell, KcFrameToast } from './kc-frame-contract';

/** Provided only when the frame around the app is drawn outside it; the app frame then draws the content alone. */
export interface KcFrameOutside {
  report(shell: KcFrameShell | null): void;
  onAction(handler: (action: KcFrameAction) => void): () => void;
  othersUnsaved(): boolean;
  toast(toast: KcFrameToast): void;
  confirm(request: KcFrameConfirm): Promise<void>;
  readonly ownAddress?: string;
}

export const KC_FRAME_OUTSIDE = new InjectionToken<KcFrameOutside>('KC_FRAME_OUTSIDE');
