// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcOwnerNoticePlaces } from './kc-owner-notice-places.interface';

/** The texts of one kind of notice and, where the app can deal with it, the place it leads to with the label of the way. */
export interface OwnerNoticeKeys {
  readonly what: string;
  readonly act: string;
  readonly place?: keyof KcOwnerNoticePlaces;
  readonly way?: string;
}
