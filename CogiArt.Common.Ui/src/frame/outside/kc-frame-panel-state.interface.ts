// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcFramePanelAction } from './kc-frame-panel-action.interface';

/** What an app wants in the head of its chat panel when the frame draws it; it holds nothing of the conversation. */
export interface KcFramePanelState {
  readonly showNew: boolean;
  readonly newDisabled: boolean;
  /** The app's own word for the new-conversation command; without it the library's. */
  readonly newLabel?: string;
  readonly actions: readonly KcFramePanelAction[];
}
