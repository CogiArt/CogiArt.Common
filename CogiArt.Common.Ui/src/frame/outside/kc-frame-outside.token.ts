// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { InjectionToken } from '@angular/core';
import type { KcAboutMeSuggestion } from './kc-about-me-suggestion.interface';
import { KcFrameChat } from './kc-frame-chat.interface';
import { KcFrameAction, KcFrameConfirm, KcFrameShell, KcFrameToast } from './kc-frame-contract';

/** Provided only when the frame around the app is drawn outside it; the app frame then draws the content alone. */
export interface KcFrameOutside {
  report(shell: KcFrameShell | null): void;
  onAction(handler: (action: KcFrameAction) => void): () => void;
  othersUnsaved(): boolean;
  /** Only there when the frame draws the bar: every state reported is drawn, and the app's own bar steps aside. */
  bar?(state: object | null): void;
  toast(toast: KcFrameToast): void;
  confirm(request: KcFrameConfirm): Promise<void>;
  /** Only there where the frame takes a suggestion for the «About me» card. False where it is not taken. */
  suggestAboutMe?(suggestion: KcAboutMeSuggestion): boolean;
  readonly ownAddress?: string;
  /** Only there in the frame's chat window. */
  readonly chat?: KcFrameChat;
}

export const KC_FRAME_OUTSIDE = new InjectionToken<KcFrameOutside>('KC_FRAME_OUTSIDE');
