// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcOwnerNoticePlace } from './kc-owner-notice-place.interface';

/**
 * Where the app has the cards a notice speaks of. linkSource is the card of the connection to the app this one takes its settings or
 * its sign-in from, linkClients the card of the apps connected to this one; each has the button that disconnects.
 */
export interface KcOwnerNoticePlaces {
  readonly linkSource?: KcOwnerNoticePlace;
  readonly linkClients?: KcOwnerNoticePlace;
}
