// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppLinkNotes } from './app-link-notes.interface';

export interface AppLinkPreview {
  readonly contentTag: string;
  readonly sourceName: string;
  readonly sourceAddress: string;
  readonly notes: AppLinkNotes;
}
