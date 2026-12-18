// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DeviceEventAddress } from './device-event-address.type';
import { DeviceEventKind } from './device-event-kind.type';

export interface DeviceEvent {
  readonly id: string;
  readonly occurredUtc: string;
  readonly kind: DeviceEventKind;
  readonly deviceId: string | null;
  readonly deviceName: string | null;
  readonly address: DeviceEventAddress | null;
}
