// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a frame and an app that runs inside it say to each other. Both are built on their own and each brings its own Angular, so
 * only plain data and plain functions cross; KC_FRAME_CONTRACT_VERSION says which shape they speak.
 */
import type { KcAboutMeSuggestion } from './kc-about-me-suggestion.interface';
import type { KcFrameHandle } from './kc-frame-handle.interface';
import type { KcFrameStart } from './kc-frame-start.interface';
export type { KcAboutMeSuggestion } from './kc-about-me-suggestion.interface';
export type { KcFrameChat } from './kc-frame-chat.interface';
export type { KcFrameConfirm } from './kc-frame-confirm.interface';
export type { KcFrameToast } from './kc-frame-toast.interface';
export type { KcFrameShellItem } from './kc-frame-shell-item.interface';
export type { KcFrameHandle } from './kc-frame-handle.interface';
export type { KcFrameStart } from './kc-frame-start.interface';
export type { KcFrameReport } from './kc-frame-report.interface';
export type { KcFramePanelAction } from './kc-frame-panel-action.interface';
export type { KcFramePanelState } from './kc-frame-panel-state.interface';
export type { KcFrameShell } from './kc-frame-shell.interface';
export type { KcFrameHost } from './kc-frame-host.interface';

export const KC_FRAME_CONTRACT_VERSION = 1;
/** The global a frame sets before it loads an app's main module; without it the app starts alone. */
export const KC_FRAME_HOST_PROPERTY = 'kcFrameHost';

/** What the person did on the frame's side of an app. */
export type KcFrameAction =
  | { readonly type: 'search'; readonly value: string; readonly submit: boolean }
  | { readonly type: 'filter'; readonly value: string }
  | { readonly type: 'bell' }
  | { readonly type: 'signOut' }
  | { readonly type: 'bar'; readonly command: object }
  /** For the app that shows the «About me» card; null takes the suggestion back. */
  | { readonly type: 'aboutMe'; readonly suggestion: KcAboutMeSuggestion | null }
  | { readonly type: 'panel'; readonly command: 'new' | 'close' }
  | { readonly type: 'panel'; readonly command: 'action'; readonly key: string };

export type KcFrameMount = (element: HTMLElement, start: KcFrameStart) => Promise<KcFrameHandle>;
