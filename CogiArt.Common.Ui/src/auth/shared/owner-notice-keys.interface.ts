// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcOwnerNoticePlaces } from './kc-owner-notice-places.interface';

/** The texts of one kind of notice and, where the app can deal with it, the place it leads to with the label of the way. */
export interface OwnerNoticeKeys {
  readonly what: string;
  /** Instead of what for a notice whose name counts more than one time. */
  readonly whatMore?: string;
  readonly act: string;
  /** Instead of act where the bar only leads to the window: the button named by act is not on screen there. */
  readonly actBehindWindow?: string;
  /** Instead of act inside a frame without such a window: the button is on the app's own page. */
  readonly actOnOwnPage?: string;
  readonly place?: keyof KcOwnerNoticePlaces;
  readonly way?: string;
}
