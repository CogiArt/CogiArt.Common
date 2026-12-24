// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppLinkAddressChange } from './app-link-address-change.interface';
import { AppLinkDefaultQuestion } from './app-link-default-question.interface';
import { AppLinkEntry } from './app-link-entry.interface';

export interface AppLinkNotes {
  readonly providers: readonly AppLinkEntry[];
  readonly defaultNotUsable: string | null;
  readonly defaultNow: string | null;
  readonly defaultQuestion: AppLinkDefaultQuestion | null;
  readonly defaultInCloud: boolean;
  readonly skippedModels: readonly string[];
  readonly switchedOffModels: readonly string[];
  readonly onlyAtSource: readonly string[];
  readonly keptUntilShared: readonly string[];
  readonly addressChanges: readonly AppLinkAddressChange[];
}
