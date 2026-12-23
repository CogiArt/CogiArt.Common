// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppLinkAddressChange } from './app-link-address-change.interface';
import { AppLinkEntry } from './app-link-entry.interface';

export interface AppLinkNotes {
  readonly providers: readonly AppLinkEntry[];
  readonly defaultNotUsable: string | null;
  readonly skippedModels: readonly string[];
  readonly switchedOffModels: readonly string[];
  readonly onlyAtSource: readonly string[];
  readonly addressChanges: readonly AppLinkAddressChange[];
}
