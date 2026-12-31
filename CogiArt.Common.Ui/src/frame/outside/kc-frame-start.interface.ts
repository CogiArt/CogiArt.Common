// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcFrameChat } from './kc-frame-chat.interface';
import { KcFrameConfirm } from './kc-frame-confirm.interface';
import { KcFrameToast } from './kc-frame-toast.interface';
import { KcFrameReport } from './kc-frame-report.interface';
import { KC_FRAME_CONTRACT_VERSION } from './kc-frame-contract';

export interface KcFrameStart {
  readonly version: typeof KC_FRAME_CONTRACT_VERSION;
  /** Name of the app; keeps the ids of its component styles apart from another app's. */
  readonly name: string;
  /** Prefix of the app's addresses in the router, for example /notes. */
  readonly base: string;
  /** Set for an app shown inside another app's page: its router leaves the address of the browser alone. */
  readonly quiet?: boolean;
  /** With quiet: the page the app starts on, since there is no address it could read it from. */
  readonly path?: string;
  /** Whether the app follows the theme and language of the page. Left out: an app with quiet owns them, every other app follows them. */
  readonly followsPage?: boolean;
  readonly apiBase: string;
  readonly assetBase: string;
  readonly nonce: string;
  readonly report: (report: KcFrameReport) => void;
  /** Whether another app of the frame holds something a reload of the page would lose. */
  readonly othersUnsaved: () => boolean;
  /** Given when the frame draws the input bar itself; an app that knows nothing of it keeps its own. The state is the bar's (KcFrameBarState). */
  readonly bar?: (state: object | null) => void;
  readonly toast?: (toast: KcFrameToast) => void;
  /** Ends when the window is gone or the person came back; what changed is read from the server again. */
  readonly confirm?: (request: KcFrameConfirm) => Promise<void>;
  /** Given in the frame's chat window, where the app's chat page is shown alone. */
  readonly chat?: KcFrameChat;
  /** The app's own address, where what the frame refuses is changed; missing when the frame does not know it. */
  readonly ownAddress?: string;
}
