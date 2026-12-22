// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppLinkEntryKind } from './app-link-entry-kind.type';

export interface AppLinkEntry {
  readonly providerId: string;
  readonly providerName: string;
  readonly kind: AppLinkEntryKind;
  readonly baseUrl: string | null;
}
