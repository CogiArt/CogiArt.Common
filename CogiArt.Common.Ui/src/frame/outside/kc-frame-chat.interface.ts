// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcFramePanelState } from './kc-frame-panel-state.interface';

/** What the chat window of a frame does for the chat page shown in it. */
export interface KcFrameChat {
  /** Shows the list of every app's conversations; missing where the window has none. */
  showAll?(): void;
  /** Closes the window. */
  close(): void;
  /** Has a page of the app opened in the frame's main window: a name the frame knows and the id it takes, never an address. */
  open(page: string, id: string): void;
  /** Given when the window draws the card and the head: every state reported is drawn, and null means that no panel is shown. */
  panel?(state: KcFramePanelState | null): void;
}
