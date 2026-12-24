// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppLinkLinkState } from './app-link-link-state.type';
import { AppLinkNotes } from './app-link-notes.interface';
import { AppLinkRestingProvider } from './app-link-resting-provider.interface';
import { AppLinkProblem } from './app-link-problem.type';

export interface AppLinkStatus {
  readonly state: AppLinkLinkState;
  readonly sourceName: string | null;
  readonly sourceAddress: string | null;
  readonly lastCheckUtc: string | null;
  readonly lastSuccessUtc: string | null;
  readonly problem: AppLinkProblem;
  readonly notes: AppLinkNotes;
  readonly missingSections: readonly string[];
  readonly profileName: string | null;
  readonly pictureVersion: string | null;
  /** Providers held back until the owner confirms where they point now. */
  readonly resting?: readonly AppLinkRestingProvider[];
}
