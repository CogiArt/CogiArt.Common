// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcNotifier } from './kc-notifier.interface';

export interface KcNotifierFactory {
  readonly useFactory: () => KcNotifier;
}
