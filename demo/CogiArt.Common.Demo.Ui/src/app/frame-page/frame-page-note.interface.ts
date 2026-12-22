// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface FramePageNote {
  readonly title: string;
  readonly meta: string;
  readonly badges: readonly string[];
  readonly text: string;
  readonly todo: string;
}
