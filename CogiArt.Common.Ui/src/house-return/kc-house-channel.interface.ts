// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcHouseChannelMessage } from './kc-house-channel-message.type';

export interface KcHouseChannel {
  postMessage(message: KcHouseChannelMessage): void;
  listen(listener: (event: { data: unknown }) => void): void;
  close(): void;
}
