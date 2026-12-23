// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppLinkLinkState } from './app-link-link-state.type';
import { AppLinkNotes } from './app-link-notes.interface';
import { AppLinkPictureState } from './app-link-picture-state.type';
import { AppLinkProblem } from './app-link-problem.type';

export interface AppLinkStatus {
  readonly state: AppLinkLinkState;
  readonly sourceName: string | null;
  readonly sourceAddress: string | null;
  readonly lastCheckUtc: string | null;
  readonly lastSuccessUtc: string | null;
  readonly problem: AppLinkProblem;
  readonly notes: AppLinkNotes;
  readonly picture: AppLinkPictureState;
  readonly pictureVersion: string | null;
}
