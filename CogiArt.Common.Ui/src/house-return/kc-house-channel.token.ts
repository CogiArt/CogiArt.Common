// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** Opens the channel between the tabs of one app; a spec puts its own in its place. */
import { InjectionToken } from '@angular/core';
import { KcHouseChannel } from './kc-house-channel.interface';

const CHANNEL_NAME = 'kc-house';

export const KC_HOUSE_CHANNEL = new InjectionToken<() => KcHouseChannel>('KC_HOUSE_CHANNEL', {
  providedIn: 'root',
  factory: () => () => {
    const channel = new BroadcastChannel(CHANNEL_NAME);
    return {
      postMessage: (message) => channel.postMessage(message),
      listen: (listener) => channel.addEventListener('message', listener),
      close: () => channel.close(),
    };
  },
});
